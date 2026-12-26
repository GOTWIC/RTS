using System;

namespace Rts.Sim
{
    // What only some ships can do: shields, cloaks, jammers, hangars, disabling shots and wormholes.
    public sealed partial class World
    {
        public const int MaxWormholes = 32;
        private const float LeastWormholeLength = 100f;
        private const float WormholeOffset = 34f; // Between the ship that opens it and its near end
        private const float OrphanLoss = 0.05f; // Share of its hit points that a craft without a ship loses per second

        // Per unit
        private readonly int[] _uDisabledUntil;
        private readonly int[] _uVisibleUntil; // Cloaked ships only
        private readonly float[] _uShield;
        private readonly int[] _uShieldDownUntil; // Tick, 0 while it works
        private readonly int[] _uShieldHit;
        private readonly EntityId[] _uCarrier; // Of a craft
        private readonly byte[] _uAboard; // Craft in the hangar
        private readonly byte[] _uAway; // Craft outside
        private readonly float[] _uHangarWork; // Seconds done on the next craft
        private readonly EntityId[] _uTarget2;
        private readonly int[] _uNextFire2;
        private readonly int[] _uReadyAt; // Tick at which the ability can be used again

        // Slot of the shield ship that covers a unit, or -1. Worked out every tick, never saved.
        private readonly int[] _cover;
        private bool _hasCover;

        // Hostile jammers of the faction whose fog is being refreshed
        private int[] _jammers = new int[16];

        private readonly int[] _wEnd = new int[MaxWormholes]; // Tick, 0 for a free entry
        private readonly ushort[] _wFaction = new ushort[MaxWormholes];
        private readonly Vec2[] _wNear = new Vec2[MaxWormholes];
        private readonly Vec2[] _wFar = new Vec2[MaxWormholes];
        private readonly int[] _wPassed = new int[MaxWormholes];

        private void ResetSpecials(int i, int type)
        {
            ref readonly UnitRuntime stats = ref _unitStats[type];
            _uDisabledUntil[i] = 0;
            _uVisibleUntil[i] = 0;
            _uShield[i] = stats.ShieldHp;
            _uShieldDownUntil[i] = 0;
            _uShieldHit[i] = 0;
            _uCarrier[i] = EntityId.None;
            _uAboard[i] = (byte)stats.HangarSize;
            _uAway[i] = 0;
            _uHangarWork[i] = 0f;
            _uTarget2[i] = EntityId.None;
            _uNextFire2[i] = _tick;
            _uReadyAt[i] = 0;
        }

        // ------------------------------------------------------------------ Disabling shots

        private bool IsDisabled(int i) => _tick < _uDisabledUntil[i];

        // A disabled ship stays as it is until it recovers, and larger ones cannot be hit again for a while after that.
        private void Disable(int i, int ticks)
        {
            float rest = _data.DisableRest[_unitStats[_uType[i]].Size] * _config.TickRate;
            if (_uDisabledUntil[i] == 0 || _tick >= _uDisabledUntil[i] + rest) _uDisabledUntil[i] = _tick + ticks;
        }

        // ------------------------------------------------------------------ Cloaks

        private bool IsCloaked(int i) =>
            _unitStats[_uType[i]].CloakTicks > 0 && _tick >= _uVisibleUntil[i] && !IsDisabled(i);

        /// <summary>Whether a viewer sees a unit: its own side always does, others need vision and no cloak in the way.</summary>
        private bool CanSeeUnit(int viewer, int i) =>
            viewer == ServerView || (IsFactionId(viewer) &&
            (AreAllied(viewer, _uFaction[i]) || (IsVisible(viewer, _uPos[i]) && !IsCloaked(i))));

        // Firing gives a cloaked ship away, so it only does that when it was sent to fight.
        private bool HoldsFire(int i, in UnitRuntime stats)
        {
            if (stats.CloakTicks == 0) return false;
            OrderType order = _uOrder[i].Type;
            if (order == OrderType.Move || order == OrderType.Enter) return true;
            return (order == OrderType.Idle || order == OrderType.Follow) && IsCloaked(i);
        }

        // ------------------------------------------------------------------ Shield ships

        private void UpdateShipShields()
        {
            if (_hasCover) Array.Fill(_cover, -1);
            _hasCover = false;
            for (int i = 0; i < _units.High; i++)
            {
                if (_units.Alive[i] == 0) continue;
                ref readonly UnitRuntime stats = ref _unitStats[_uType[i]];
                if (stats.ShieldRadius <= 0f) continue;
                if (_uShieldDownUntil[i] != 0)
                {
                    if (_tick < _uShieldDownUntil[i]) continue;
                    _uShieldDownUntil[i] = 0;
                    _uShield[i] = stats.ShieldHp * _data.ShieldRestartShare;
                    Emit(new SimEvent
                    {
                        Type = SimEventType.ShieldUp, Faction = _uFaction[i], Source = _units.IdOf(i), Position = _uPos[i]
                    });
                }
                else if (_uShield[i] < stats.ShieldHp)
                {
                    bool quiet = _uShieldHit[i] == 0 || _tick - _uShieldHit[i] >= _data.ShieldQuietTime * _config.TickRate;
                    _uShield[i] = MathF.Min(stats.ShieldHp, _uShield[i] + stats.ShieldRecharge * _dt * (quiet ? 1f : 0.5f));
                }
                if (IsDisabled(i) || _uShield[i] <= 0f) continue;

                _hasCover = true;
                int found = CollectUnits(_uPos[i], stats.ShieldRadius, false);
                for (int k = 0; k < found; k++)
                {
                    int j = _scratch[k];
                    // Where shields overlap, the strongest one takes the hits
                    if (AreAllied(_uFaction[i], _uFaction[j]) && (_cover[j] < 0 || _uShield[_cover[j]] < _uShield[i])) _cover[j] = i;
                }
            }
        }

        /// <summary>Takes the share of the shield ship that covers a unit. Returns what is left for the unit.</summary>
        private float AbsorbWithCover(int j, float damage, int attacker)
        {
            int i = _hasCover ? _cover[j] : -1;
            if (i < 0 || _uShield[i] <= 0f || _uHp[i] <= 0f) return damage;
            ref readonly UnitRuntime stats = ref _unitStats[_uType[i]];
            _uShieldHit[i] = _tick;
            float absorbed = MathF.Min(damage * stats.ShieldReduction, _uShield[i]);
            _uShield[i] -= absorbed;
            if (_uShield[i] <= 0f)
            {
                _uShield[i] = 0f;
                _uShieldDownUntil[i] = Math.Max(1, _tick + (int)MathF.Round(_data.ShieldDownTime * _config.TickRate));
                Emit(new SimEvent
                {
                    Type = SimEventType.ShieldDown, Faction = _uFaction[i], OtherFaction = (ushort)attacker,
                    Source = _units.IdOf(i), Position = _uPos[i]
                });
            }
            return damage - absorbed;
        }

        // ------------------------------------------------------------------ Jammers

        // Inside the area of a hostile jammer, a faction only sees what is close to its own things. Whatever vision it
        // has there otherwise, a radar ship included, does not count.
        private void ApplyJammers(int faction)
        {
            int count = 0;
            for (int i = 0; i < _units.High; i++)
            {
                if (_units.Alive[i] == 0 || _unitStats[_uType[i]].JamRadius <= 0f) continue;
                if (IsDisabled(i) || AreAllied(faction, _uFaction[i])) continue;
                if (count == _jammers.Length) Array.Resize(ref _jammers, count * 2);
                _jammers[count++] = i;
                Stamp(_fogVisible, faction, _uPos[i], _unitStats[_uType[i]].JamRadius, true);
            }
            if (count == 0) return;
            for (int i = 0; i < _units.High; i++)
            {
                if (_units.Alive[i] == 0 || !AreAllied(faction, _uFaction[i])) continue;
                float vision = MathF.Min(_unitStats[_uType[i]].Vision, _data.JammedVision);
                if (IsJammed(_uPos[i], vision, count)) Stamp(_fogVisible, faction, _uPos[i], vision);
            }
            for (int b = 0; b < _baseCount; b++)
            {
                if (!AreAllied(faction, _bOwner[b])) continue;
                float vision = MathF.Min(VisionOf(b), _obstacleRadius[b] + _data.JammedVision);
                if (IsJammed(_bPos[b], vision, count)) Stamp(_fogVisible, faction, _bPos[b], vision);
            }
        }

        private bool IsJammed(Vec2 position, float vision, int jammers)
        {
            for (int k = 0; k < jammers; k++)
            {
                float reach = vision + _unitStats[_uType[_jammers[k]]].JamRadius + _fogCell;
                if (Vec2.DistanceSquared(position, _uPos[_jammers[k]]) < reach * reach) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ Second set of guns

        private void FireSecondary(int i, in UnitRuntime stats)
        {
            int weaponIndex = SecondaryWeapon(_uType[i]);
            ref readonly WeaponRuntime weapon = ref _weapons[weaponIndex];
            int faction = _uFaction[i];
            EntityId target = _uTarget2[i];
            if (!target.IsNone && (!IsHostileVisible(faction, target, out Vec2 at, out float r) ||
                                   Vec2.Distance(at, _uPos[i]) - r > weapon.Range)) target = EntityId.None;
            int phase = _tick + i;
            if (target.IsNone ? (phase & 3) == 0 : (phase & ReconsiderMask) == 0)
            {
                EntityId found = AcquireEnemy(faction, _uPos[i], weapon.Range, weapon.MinRange, weaponIndex);
                if (!found.IsNone) target = found;
            }
            _uTarget2[i] = target;
            if (target.IsNone || _tick < _uNextFire2[i]) return;
            GetTargetPosition(target, out Vec2 position, out _);
            Vec2 direction = (position - _uPos[i]).NormalizedOr(_uFacing[i]);
            if (Fire(weaponIndex, faction, _units.IdOf(i), _uPos[i] + direction * stats.Radius, target, position))
                _uNextFire2[i] = _tick + weapon.CooldownTicks;
        }

        // ------------------------------------------------------------------ Hangars

        // Craft fly at their target, shoot on the way, pass it, turn around and come again. Without a target they go home.
        private void DoCraft(int i, in UnitRuntime stats)
        {
            int home = ResolveUnit(_uCarrier[i]);
            if (home < 0)
            {
                // Nowhere to land any more
                bool alive = _uHp[i] > 0f;
                _uHp[i] -= stats.MaxHp * OrphanLoss * _dt;
                if (alive && _uHp[i] <= 0f)
                {
                    _dying[_dyingCount] = i;
                    _dyingBy[_dyingCount++] = Neutral;
                    return;
                }
            }

            EntityId target = _uTarget[i];
            bool usable = CraftCanReach(i, home, target, out Vec2 position, out float radius);
            int phase = _tick + i;
            if (usable ? (phase & ReconsiderMask) == 0 : (phase & 3) == 0)
            {
                EntityId found = Acquire(i, stats, stats.AcquireRange);
                if (CraftCanReach(i, home, found, out Vec2 p, out float r) ||
                    (!usable && home >= 0 && CraftCanReach(i, home, found = _uTarget[home], out p, out r)))
                {
                    target = found;
                    position = p;
                    radius = r;
                    usable = true;
                }
            }
            _uTarget[i] = usable ? target : EntityId.None;
            if (!usable)
            {
                _uEngage[i] = EngageFree;
                if (home >= 0) SetGoal(i, _uPos[home], 0f, stats.Speed, false);
                return;
            }

            TryFire(i, stats, target, position);
            if (_uEngage[i] == EngageFree)
            {
                SetGoal(i, position, 0f, stats.Speed, false);
                if (Vec2.Distance(position, _uPos[i]) > radius + stats.EngageRange * 0.25f) return;
                // Break off to one side, a different one for each craft
                float turn = (i & 1) == 0 ? 0.7f : -0.7f;
                Vec2 away = _uFacing[i].Rotated(MathF.Cos(turn), MathF.Sin(turn));
                _uGuard[i] = ClampToMap(_uPos[i] + away * (stats.EngageRange + radius), stats.Radius);
                _uEngage[i] = EngageActive;
            }
            SetGoal(i, _uGuard[i], 0f, stats.Speed, false);
            if (Vec2.DistanceSquared(_uPos[i], _uGuard[i]) < 20f * 20f || ((phase & StuckMask) == 0)) _uEngage[i] = EngageFree;
        }

        private bool CraftCanReach(int i, int home, EntityId target, out Vec2 position, out float radius)
        {
            if (!IsHostileVisible(_uFaction[i], target, out position, out radius)) return false;
            if (home < 0) return true;
            float reach = _unitStats[_uType[home]].EngageRange * 1.2f + radius;
            return Vec2.DistanceSquared(position, _uPos[home]) < reach * reach;
        }

        // After everything has moved: craft land and start, and lost ones are replaced.
        private void UpdateHangars()
        {
            int high = _units.High;
            for (int i = 0; i < high; i++)
            {
                if (_units.Alive[i] == 0) continue;
                ref readonly UnitRuntime stats = ref _unitStats[_uType[i]];
                if (stats.IsCraft && _uTarget[i].IsNone)
                {
                    int home = ResolveUnit(_uCarrier[i]);
                    if (home < 0) continue;
                    float reach = _unitRadius[_uType[home]] + 3f;
                    if (Vec2.DistanceSquared(_uPos[i], _uPos[home]) > reach * reach) continue;
                    _uAboard[home]++;
                    RemoveUnit(i, Neutral, true);
                    continue;
                }
                if (stats.HangarSize == 0 || IsDisabled(i)) continue;

                HangarDef hangar = _data.Units[_uType[i]].Hangar;
                if (_uAboard[i] + _uAway[i] < stats.HangarSize)
                {
                    _uHangarWork[i] += _dt;
                    if (_uHangarWork[i] >= hangar.BuildTime - ProgressSlack)
                    {
                        _uHangarWork[i] = 0f;
                        _uAboard[i]++;
                    }
                }
                if (_uAboard[i] == 0 || _tick < _uNextFire[i] || _uTarget[i].IsNone) continue;
                if (!IsHostileVisible(_uFaction[i], _uTarget[i], out Vec2 position, out float radius)) continue;
                if (Vec2.Distance(position, _uPos[i]) - radius > stats.EngageRange) continue;

                // Left and right in turn: out of the bow, or out of the halls along the sides
                Vec2 forward = _uFacing[i], side = new Vec2(forward.Z, -forward.X);
                if ((_uAboard[i] & 1) != 0) side = side * -1f;
                Vec2 from = hangar.SideLaunch
                    ? side * stats.Radius + forward * (stats.Radius * ((_uAboard[i] & 2) == 0 ? 0.1f : -0.57f))
                    : forward * stats.Radius + side * (stats.Radius * 0.35f);
                int craft = CreateUnit((int)hangar.Craft, _uFaction[i], _uPos[i] + from, hangar.SideLaunch ? side : forward);
                if (craft < 0) continue;
                _uCarrier[craft] = _units.IdOf(i);
                _uSpeed[craft] = _unitStats[(int)hangar.Craft].Speed * 0.5f;
                _uTarget[craft] = _uTarget[i];
                _uAboard[i]--;
                _uAway[i]++;
                _uNextFire[i] = _tick + Math.Max(1, (int)MathF.Round(hangar.LaunchTime * _config.TickRate));
            }
        }

        // ------------------------------------------------------------------ Wormholes

        /// <summary>Price of the next wormhole of a faction in void energy, 0 if it has no void base to charge one.</summary>
        public float WormholePrice(int faction)
        {
            if (!IsFactionId(faction) || _fTotals[faction].VoidBases == 0) return 0f;
            return _data.WormholeShare * _fTotals[faction].VoidStorage / _fTotals[faction].VoidBases;
        }

        private RejectReason OpenWormhole(int faction, int count, Vec2 position)
        {
            int ship = -1;
            bool any = false;
            for (int k = 0; k < count && ship < 0; k++)
            {
                int i = _commandUnits[k];
                if (!_unitStats[_uType[i]].OpensWormholes) continue;
                any = true;
                if (_tick >= _uReadyAt[i] && !IsDisabled(i)) ship = i;
            }
            if (!any) return RejectReason.WrongUnitType;
            if (ship < 0) return RejectReason.NotReady;
            int w = Array.IndexOf(_wEnd, 0);
            if (w < 0) return RejectReason.NotReady;

            Vec2 far = WormholePoint(position), near = WormholePoint(_uPos[ship] + _uFacing[ship] * WormholeOffset);
            if (!IsExplored(faction, far) || Vec2.Distance(far, near) < LeastWormholeLength) return RejectReason.InvalidPosition;
            float price = WormholePrice(faction);
            if (price <= 0f || _fVoid[faction] < price) return RejectReason.InsufficientResources;

            _fVoid[faction] -= price;
            _uReadyAt[ship] = _tick + (int)MathF.Round(_data.WormholeCooldown * _config.TickRate);
            _uQueueCount[ship] = 0;
            StartOrder(ship, default);
            _wEnd[w] = _tick + Math.Max(1, (int)MathF.Round(_data.WormholeTime * _config.TickRate));
            _wFaction[w] = (ushort)faction;
            _wNear[w] = near;
            _wFar[w] = far;
            _wPassed[w] = 0;
            Emit(new SimEvent
            {
                Type = SimEventType.WormholeOpened, Faction = (ushort)faction, Source = _units.IdOf(ship), Position = near,
                TargetPosition = far, Value = _data.WormholeTime
            });
            return RejectReason.None;
        }

        // Far enough from rocks and bases for ships to come out.
        private Vec2 WormholePoint(Vec2 p)
        {
            for (int b = 0; b < _baseCount; b++)
            {
                float reach = _obstacleRadius[b] + _data.WormholeRadius + 20f;
                Vec2 offset = p - _bPos[b];
                if (offset.LengthSquared < reach * reach) p = _bPos[b] + offset.NormalizedOr(new Vec2(0f, 1f)) * reach;
            }
            return FreePoint(p, _data.WormholeRadius);
        }

        private void UpdateWormholes()
        {
            for (int w = 0; w < MaxWormholes; w++)
                if (_wEnd[w] != 0 && _tick >= _wEnd[w]) _wEnd[w] = 0;
        }

        // The wormhole that has an end here, or -1.
        private int WormholeAt(Vec2 p, float reach, out bool isNear)
        {
            isNear = false;
            for (int w = 0; w < MaxWormholes; w++)
            {
                if (_wEnd[w] == 0) continue;
                isNear = Vec2.DistanceSquared(p, _wNear[w]) <= reach * reach;
                if (isNear || Vec2.DistanceSquared(p, _wFar[w]) <= reach * reach) return w;
            }
            return -1;
        }

        private void DoEnter(int i, in UnitRuntime stats)
        {
            Vec2 end = _uOrder[i].Position;
            int w = WormholeAt(end, 1f, out bool isNear);
            if (w < 0)
            {
                FinishOrder(i); // It closed
                return;
            }
            if (Vec2.Distance(_uPos[i], end) > _data.WormholeRadius * 0.6f)
            {
                SetGoal(i, end, 0f, stats.Speed, false);
                return;
            }
            Vec2 exit = isNear ? _wFar[w] : _wNear[w];
            // Everyone moves on to a place of their own, in a growing spiral around the exit
            int n = _wPassed[w]++;
            float angle = n * 2.39996f, distance = _data.WormholeRadius + stats.Radius * 2.4f * MathF.Sqrt(n);
            var direction = new Vec2(MathF.Sin(angle), MathF.Cos(angle));
            Emit(new SimEvent
            {
                Type = SimEventType.UnitWarped, Faction = _uFaction[i], Source = _units.IdOf(i), Position = _uPos[i], TargetPosition = exit
            });
            _uPos[i] = ClampToMap(exit + direction * 2f, stats.Radius);
            _uFacing[i] = direction;
            _uTarget[i] = EntityId.None;
            if (_uQueueCount[i] > 0) FinishOrder(i);
            else StartOrder(i, new Order { Type = OrderType.Move, Position = FreePoint(exit + direction * distance, stats.Radius), SpeedCap = stats.Speed });
        }

        /// <summary>False if the entry is free or the viewer sees neither end. Its own side always sees both.</summary>
        public bool TryGetWormhole(int viewer, int index, out WormholeInfo info)
        {
            info = default;
            if (index < 0 || index >= MaxWormholes || _wEnd[index] == 0) return false;
            info.SeesNear = CanSee(viewer, _wFaction[index], _wNear[index]);
            info.SeesFar = CanSee(viewer, _wFaction[index], _wFar[index]);
            if (!info.SeesNear && !info.SeesFar) return false;
            info.Index = index;
            info.Faction = _wFaction[index];
            info.EndTick = _wEnd[index];
            if (info.SeesNear) info.Near = _wNear[index];
            if (info.SeesFar) info.Far = _wFar[index];
            return true;
        }
    }
}
