using System;
using System.Collections.Generic;
using System.IO;
using Rts.Protocol;
using Rts.Sim;

namespace Rts.Session
{
    // Clans: players who share sight, can't hurt each other and win together. In the simulation a clan is an alliance.
    public sealed partial class ServerGame
    {
        private sealed class Clan
        {
            public int Id;
            public string Name = "", Tag = "";
            public int Leader;
            public bool Open = true;
            public readonly SortedSet<int> Members = new SortedSet<int>();
            public readonly HashSet<int> Invited = new HashSet<int>();
            public readonly SortedSet<int> Requests = new SortedSet<int>();
        }

        private struct AiAnswer { public int Clan, Faction, Tick; public bool Yes; }

        private const int MaxClans = 256, MaxRequests = 32;
        /// <summary>Seconds after leaving a clan before joining or founding another one.</summary>
        private const int ClanCooldown = 60;

        private readonly SortedDictionary<int, Clan> clans = new SortedDictionary<int, Clan>();
        private readonly Dictionary<int, int> clanCooldown = new Dictionary<int, int>();
        private readonly List<AiAnswer> answers = new List<AiAnswer>();
        private int nextClan = 1;
        private bool clansChanged;

        /// <summary>An AI turned down an invitation: its faction, and who had invited it.</summary>
        public event Action<int, int> InvitationDeclined;

        private Clan ClanOf(int faction) => clans.TryGetValue(World.GetAlliance(faction), out Clan clan) ? clan : null;

        private void ReceiveClan(Client client, ref BitReader r)
        {
            var action = (ClanAction)r.Read(4);
            int target = (int)r.ReadVar();
            string name = Wire.ReadString(ref r), tag = Wire.ReadString(ref r);
            if (r.Failed || client.Spectates) { BadMessages++; return; }
            if (client.CommandBudget < 5f) { return; }
            client.CommandBudget -= 5f;
            ClanResult result = Apply(client.Player.Faction, action, target, name, tag);
            if (result == ClanResult.Done) { return; }
            Begin(ServerMessage.ClanRefused);
            writer.Write((uint)result, 8);
            End(client.Connection, Delivery.Reliable);
        }

        /// <summary>One clan action of a player or an AI.</summary>
        public ClanResult Apply(int faction, ClanAction action, int target = 0, string name = "", string tag = "")
        {
            if (!settings.AllowClans) { return ClanResult.NotAllowed; }
            if (!World.TryGetFaction(faction, out FactionInfo info) || info.State != FactionState.Alive) { return ClanResult.NotAllowed; }
            Clan own = ClanOf(faction);
            bool leads = own != null && own.Leader == faction;
            switch (action)
            {
                case ClanAction.Create: return Create(faction, own, name, tag);
                case ClanAction.Join:
                    if (own != null) { return ClanResult.AlreadyInClan; }
                    if (!clans.TryGetValue(target, out Clan wanted)) { return ClanResult.NoSuchClan; }
                    if (IsCoolingDown(faction)) { return ClanResult.TooSoon; }
                    if (wanted.Members.Count >= MaxClanSize) { return ClanResult.ClanFull; }
                    if (wanted.Open || wanted.Invited.Contains(faction)) { AddMember(wanted, faction); return ClanResult.Done; }
                    if (wanted.Requests.Count >= MaxRequests) { return ClanResult.NotAllowed; }
                    if (wanted.Requests.Add(faction)) { clansChanged = true; Tell(wanted.Leader, NameOf(faction) + " asks to join your clan"); }
                    // An AI that leads a clan decides by itself
                    if (players[wanted.Leader]?.Brain != null) { AskAi(wanted.Id, faction, faction); }
                    return ClanResult.Done;
                case ClanAction.Leave:
                    if (own == null) { return ClanResult.NotInClan; }
                    RemoveMember(own, faction, NameOf(faction) + " left the clan");
                    return ClanResult.Done;
                case ClanAction.Invite:
                    if (own == null) { return ClanResult.NotInClan; }
                    if (!leads) { return ClanResult.NotLeader; }
                    if (own.Members.Count >= MaxClanSize) { return ClanResult.ClanFull; }
                    if (!IsAlive(target) || target == faction) { return ClanResult.NoSuchPlayer; }
                    if (ClanOf(target) != null) { return ClanResult.PlayerHasClan; }
                    if (own.Requests.Contains(target)) { AddMember(own, target); return ClanResult.Done; }
                    if (!own.Invited.Add(target)) { return ClanResult.Done; }
                    clansChanged = true;
                    Tell(target, $"{NameOf(faction)} invites you to the clan {own.Name}");
                    if (players[target]?.Brain != null && !IsConnected(target)) { AskAi(own.Id, target, faction); }
                    return ClanResult.Done;
                case ClanAction.Decline:
                    // The invited player says no, or the leader refuses a request
                    if (leads && own.Requests.Remove(target)) { clansChanged = true; Tell(target, $"{own.Name} declined your request"); return ClanResult.Done; }
                    if (clans.TryGetValue(target, out Clan declined) && declined.Invited.Remove(faction)) { clansChanged = true; Tell(declined.Leader, NameOf(faction) + " declined your invitation"); return ClanResult.Done; }
                    return ClanResult.NoSuchClan;
                case ClanAction.Kick:
                case ClanAction.Promote:
                    if (!leads) { return own == null ? ClanResult.NotInClan : ClanResult.NotLeader; }
                    if (target == faction || !own.Members.Contains(target)) { return ClanResult.NoSuchPlayer; }
                    if (action == ClanAction.Kick) { RemoveMember(own, target, NameOf(target) + " was removed from the clan"); }
                    else { own.Leader = target; clansChanged = true; TellClan(own, NameOf(target) + " leads the clan now"); }
                    return ClanResult.Done;
                case ClanAction.SetOpen:
                    if (!leads) { return own == null ? ClanResult.NotInClan : ClanResult.NotLeader; }
                    own.Open = target != 0;
                    clansChanged = true;
                    return ClanResult.Done;
                default: return ClanResult.NotAllowed;
            }
        }

        private int MaxClanSize => settings.MaxClanSize > 0 ? settings.MaxClanSize : Math.Max(2, ActiveFactions() / 3);

        private int ActiveFactions()
        {
            int count = 0;
            for (int f = 1; f < players.Length; f++) { if (IsInPlay(f)) { count++; } }
            return count;
        }

        private bool IsAlive(int faction) => faction > 0 && World.TryGetFaction(faction, out FactionInfo info) && info.State == FactionState.Alive;

        private bool IsCoolingDown(int faction) => clanCooldown.TryGetValue(faction, out int until) && World.Tick < until;

        private ClanResult Create(int faction, Clan own, string name, string tag)
        {
            name = CleanText(name);
            tag = CleanText(tag).ToUpperInvariant();
            if (own != null) { return ClanResult.AlreadyInClan; }
            if (IsCoolingDown(faction)) { return ClanResult.TooSoon; }
            if (name.Length < 3 || name.Length > ProtocolInfo.MaxClanName || tag.Length < 2 || tag.Length > ProtocolInfo.MaxClanTag) { return ClanResult.BadName; }
            foreach (char c in tag) { if (!char.IsLetterOrDigit(c)) { return ClanResult.BadName; } }
            foreach (Clan other in clans.Values)
            {
                if (string.Equals(other.Name, name, StringComparison.OrdinalIgnoreCase) || other.Tag == tag) { return ClanResult.NameTaken; }
            }
            if (clans.Count >= MaxClans) { return ClanResult.NotAllowed; }
            var clan = new Clan { Id = nextClan++, Name = name, Tag = tag, Leader = faction };
            clans.Add(clan.Id, clan);
            AddMember(clan, faction);
            return ClanResult.Done;
        }

        private void AddMember(Clan clan, int faction)
        {
            if (!World.SetAlliance(faction, clan.Id)) { return; }
            clan.Members.Add(faction);
            foreach (Clan any in clans.Values) { any.Invited.Remove(faction); any.Requests.Remove(faction); }
            clansChanged = playersChanged = true;
            if (clan.Members.Count > 1) { TellClan(clan, NameOf(faction) + " joined the clan"); }
        }

        private void RemoveMember(Clan clan, int faction, string news)
        {
            TellClan(clan, news);
            clan.Members.Remove(faction);
            World.SetAlliance(faction, 0);
            clanCooldown[faction] = World.Tick + ClanCooldown * World.TickRate;
            if (clan.Members.Count == 0) { clans.Remove(clan.Id); }
            else if (clan.Leader == faction)
            {
                clan.Leader = clan.Members.Min;
                foreach (int member in clan.Members) { if (IsConnected(member)) { clan.Leader = member; break; } }
                TellClan(clan, NameOf(clan.Leader) + " leads the clan now");
            }
            clansChanged = playersChanged = true;
        }

        private void ForgetInClans(int faction)
        {
            foreach (Clan clan in clans.Values)
            {
                if (clan.Members.Contains(faction)) { RemoveMember(clan, faction, "A member is out of the match"); break; }
            }
            foreach (Clan clan in clans.Values) { clansChanged |= clan.Invited.Remove(faction) | clan.Requests.Remove(faction); }
            answers.RemoveAll(a => a.Faction == faction);
            clanCooldown.Remove(faction);
        }

        /// <summary>Tells one player something, if they are connected.</summary>
        private void Tell(int faction, string text)
        {
            Client client = faction > 0 && faction < players.Length ? players[faction]?.Client : null;
            if (client != null) { SendChat(client, ChatChannel.System, 0, text); }
        }

        private void TellClan(Clan clan, string text) { foreach (int member in clan.Members) { Tell(member, text); } }

        // AI members -----------------------------------------------------------------------------

        private void AskAi(int clan, int joining, int asker)
        {
            // Settled by who asks whom, so asking again doesn't help
            uint dice = (uint)(joining * 7919 + asker * 104729 + clan * 31) * 2654435761u >> 8;
            answers.Add(new AiAnswer { Clan = clan, Faction = joining, Tick = World.Tick + World.TickRate * (3 + (int)(dice % 9)), Yes = dice % 100 < 55 });
        }

        private void UpdateClans()
        {
            for (int i = answers.Count - 1; i >= 0; i--)
            {
                AiAnswer answer = answers[i];
                if (World.Tick < answer.Tick) { continue; }
                answers.RemoveAt(i);
                if (!clans.TryGetValue(answer.Clan, out Clan clan) || ClanOf(answer.Faction) != null) { continue; }
                bool invited = clan.Invited.Contains(answer.Faction), asked = clan.Requests.Contains(answer.Faction);
                if (!invited && !asked) { continue; }
                if (answer.Yes && clan.Members.Count < MaxClanSize && !IsCoolingDown(answer.Faction)) { AddMember(clan, answer.Faction); continue; }
                clan.Invited.Remove(answer.Faction);
                clan.Requests.Remove(answer.Faction);
                clansChanged = true;
                if (invited)
                {
                    Tell(clan.Leader, NameOf(answer.Faction) + " declined your invitation");
                    InvitationDeclined?.Invoke(answer.Faction, clan.Leader);
                }
                else { Tell(answer.Faction, clan.Name + " declined your request"); }
            }
            foreach (SimEvent e in World.Events)
            {
                if (e.Type != SimEventType.FactionEliminated) { continue; }
                Clan clan = null;
                foreach (Clan any in clans.Values) { if (any.Members.Contains(e.Faction)) { clan = any; break; } }
                if (clan != null) { RemoveMember(clan, e.Faction, NameOf(e.Faction) + " is out of the match"); }
            }
            if (!clansChanged) { return; }
            clansChanged = false;
            foreach (Client client in clients.Values) { SendClans(client); }
        }

        private void SendClans(Client client)
        {
            int me = client.Player.Faction;
            Begin(ServerMessage.Clans);
            writer.WriteVar((uint)MaxClanSize);
            writer.WriteVar((uint)clans.Count);
            foreach (Clan clan in clans.Values)
            {
                writer.WriteVar((uint)clan.Id);
                Wire.WriteString(writer, clan.Name);
                Wire.WriteString(writer, clan.Tag);
                writer.WriteVar((uint)clan.Leader);
                writer.WriteBool(clan.Open);
                writer.WriteBool(clan.Invited.Contains(me));
                writer.WriteBool(clan.Requests.Contains(me));
                writer.WriteVar((uint)clan.Members.Count);
                foreach (int member in clan.Members) { writer.WriteVar((uint)member); }
                // Who wants to join is only the leader's business
                bool leads = clan.Leader == me && me != 0;
                writer.WriteVar(leads ? (uint)clan.Requests.Count : 0);
                if (leads) { foreach (int faction in clan.Requests) { writer.WriteVar((uint)faction); } }
            }
            End(client.Connection, Delivery.Reliable);
        }

        private void SaveClans(BinaryWriter w)
        {
            w.Write(nextClan);
            w.Write(clans.Count);
            foreach (Clan clan in clans.Values)
            {
                w.Write(clan.Id);
                w.Write(clan.Name);
                w.Write(clan.Tag);
                w.Write(clan.Leader);
                w.Write(clan.Open);
            }
        }

        private static List<Clan> ReadClans(BinaryReader r, out int next)
        {
            next = r.ReadInt32();
            int count = r.ReadInt32();
            if (count < 0 || count > MaxClans) { throw new FormatException("clans"); }
            var result = new List<Clan>();
            for (int i = 0; i < count; i++)
            {
                result.Add(new Clan { Id = r.ReadInt32(), Name = r.ReadString(), Tag = r.ReadString(), Leader = r.ReadInt32(), Open = r.ReadBoolean() });
            }
            return result;
        }

        /// <summary>Who belongs where is part of the world's save; this only brings back names and leaders.</summary>
        private void RestoreClans(List<Clan> saved, int next)
        {
            nextClan = Math.Max(1, next);
            foreach (Clan clan in saved)
            {
                for (int f = 1; f < players.Length; f++) { if (IsAlive(f) && World.GetAlliance(f) == clan.Id) { clan.Members.Add(f); } }
                if (clan.Members.Count == 0) { continue; }
                if (!clan.Members.Contains(clan.Leader)) { clan.Leader = clan.Members.Min; }
                clans[clan.Id] = clan;
                nextClan = Math.Max(nextClan, clan.Id + 1);
            }
        }
    }
}
