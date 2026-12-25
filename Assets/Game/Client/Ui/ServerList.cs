using System;
using System.Net.Sockets;
using Rts.Net;
using UnityEngine.UIElements;

namespace Rts.Client.Ui
{
    /// <summary>The matches open on the local network. Searches as long as it is on screen.</summary>
    internal sealed class ServerList : VisualElement
    {
        private readonly Action<FoundServer> join;
        private ServerSearch search;

        public ServerList(Action<FoundServer> join)
        {
            this.join = join;
            pickingMode = PickingMode.Ignore;
            AddToClassList("servers");
            Fill();
            RegisterCallback<AttachToPanelEvent>(_ =>
            {
                try { search ??= new ServerSearch(); }
                catch (SocketException) { Clear(); Add(Ui.Text("The network can't be searched.", "servers__note")); }
            });
            RegisterCallback<DetachFromPanelEvent>(_ => { search?.Dispose(); search = null; });
            schedule.Execute(() => { if (search != null && search.Update()) { Fill(); } }).Every(200);
        }

        private void Fill()
        {
            Clear();
            if (search == null || search.Found.Count == 0) { Add(Ui.Text("Looking for open matches...", "servers__note")); return; }
            foreach (FoundServer server in search.Found)
            {
                var row = new UiButton("servers__row", _ => join(server)) { Blocked = !server.Matches };
                string count = server.Matches ? $"{server.Players} of {server.Slots} players, {server.Bases} bases" : "Other version of the game";
                Add(row.With(Ui.Text(server.Name, "servers__name"), Ui.Text(count, "servers__count")));
            }
        }
    }
}
