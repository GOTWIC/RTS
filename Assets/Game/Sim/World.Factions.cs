using System;

namespace Rts.Sim
{
    // Factions: start, joining and leaving, alliances, economy and victory.
    public sealed partial class World
    {
        private bool _matchOver;
        private int _winner;
        private int _winnerAlliance;
        private bool _hadOpponents; // A one-player world must not be won on its first tick
        private int _dominationSide; // Faction id, or minus the alliance id
        private int _dominationTicks;

        // ------------------------------------------------------------------ Alliances

        /// <summary>
        /// The one place that decides who is on whose side. True for a faction and itself, and for factions with the
        /// same alliance id. Allies share vision, do not hurt or target each other, and can repair each other.
        /// </summary>
        public bool AreAllied(int a, int b)
        {
            if (a == b) return true;
            int[] alliances = _fAlliance;
            if ((uint)a >= (uint)alliances.Length || (uint)b >= (uint)alliances.Length) return false;
            return alliances[a] != 0 && alliances[a] == alliances[b];
        }

        public int GetAlliance(int faction) => IsFactionId(faction) ? _fAlliance[faction] : 0;

        /// <summary>
        /// Server only: puts a faction in an alliance (any positive number the server picks), or in none with 0.
        /// Takes effect at once: running attacks between new allies stop, and shared vision starts or ends.
        /// </summary>
        public bool SetAlliance(int faction, int alliance)
        {
            if (!IsAliveFaction(faction) || alliance < 0) return false;
            if (_fAlliance[faction] == alliance) return true;
            _fAlliance[faction] = alliance;
            // A capture of a base that now belongs to an ally must not be completed by leftover progress.
            for (int b = 0; b < _baseCount; b++)
            {
                if (_bCapturer[b] == Neutral || !AreAllied(_bCapturer[b], _bOwner[b])) continue;
                _bCapturer[b] = Neutral;
                _bCapture[b] = 0f;
            }
            RefreshAllVision();
            Emit(new SimEvent { Type = SimEventType.AllianceChanged, Faction = (ushort)faction, Item = alliance });
            return true;
        }

        // ------------------------------------------------------------------ Joining and leaving

        private void StartMatch(MapDefinition map)
        {
            _fState[Neutral] = (byte)FactionState.Alive;
            for (int b = 0; b < _baseCount; b++)
            {
                int faction = map.Bases[b].Faction;
                bool first = faction != Neutral && _fState[faction] == (byte)FactionState.Unused;
                if (first)
                {
                    ActivateFaction(faction, faction - 1 < _config.Controllers.Length
                        ? _config.Controllers[faction - 1] : FactionController.Human);
                }
                SetOwner(b, faction);
                if (faction != Neutral) EquipStartBase(b, faction, first);
                else if (!_config.SkipGarrisons) PlaceGarrison(b);
            }
        }

        private void ActivateFaction(int faction, FactionController controller)
        {
            _fState[faction] = (byte)FactionState.Alive;
            _fController[faction] = (byte)controller;
            _fAlliance[faction] = 0;
            _fMetal[faction] = _data.StartResources.Metal;
            _fEnergy[faction] = _data.StartResources.Energy;
            _fVoid[faction] = 0;
            _fStats[faction] = default;
            ForgetVision(faction);
            Emit(new SimEvent { Type = SimEventType.FactionJoined, Faction = (ushort)faction });
        }

        private void EquipStartBase(int b, int faction, bool withUnits)
        {
            if (withUnits)
            {
                MakeHome(b);
                RecomputeTotals(faction);
            }
            for (int s = 0; s < TurretSlots; s++) ClearTurret(b * TurretSlots + s);
            for (int s = 0; s < _data.StartTurrets.Length; s++)
                PlaceTurret(b * TurretSlots + s * TurretSlots / _data.StartTurrets.Length, (int)_data.StartTurrets[s], true);
            if (!withUnits || _config.SkipStartUnits) return;

            Vec2 forward = _bSpawnDirection[b], side = new Vec2(forward.Z, -forward.X);
            float spacing = OrdinaryRadius;
            foreach (UnitType type in _data.StartUnits) spacing = MathF.Max(spacing, _unitRadius[(int)type]);
            spacing *= 2.5f;
            for (int k = 0; k < _data.StartUnits.Length; k++)
            {
                Vec2 offset = side * ((k % 4 - 1.5f) * spacing) + forward * (k / 4 * spacing);
                CreateUnit((int)_data.StartUnits[k], faction, SpawnPointOf(b) + offset, forward);
            }
        }

        private void PlaceGarrison(int b)
        {
            TurretType[] garrison = _data.GarrisonOf((BaseKind)_bKind[b], _bTier[b] + 1);
            for (int s = 0; s < garrison.Length; s++)
            {
                int t = b * TurretSlots + s * TurretSlots / garrison.Length;
                if (_tState[t] == (byte)TurretState.Building) ClearTurret(t);
                if (_tState[t] == (byte)TurretState.Empty) PlaceTurret(t, (int)garrison[s], true);
            }
        }

        /// <summary>
        /// Server only: lets a new faction join a running world on a neutral base (the one furthest from everybody
        /// else unless <paramref name="baseIndex"/> is given). Reuses the ids of eliminated factions when no new one is left.
        /// </summary>
        public bool TryAddFaction(FactionController controller, out int faction, int baseIndex = -1)
        {
            faction = 0;
            if (_matchOver) return false;
            int id = 0;
            for (int f = 1; f <= _factionCapacity && id == 0; f++)
                if (_fState[f] == (byte)FactionState.Unused) id = f;
            for (int f = 1; f <= _factionCapacity && id == 0; f++)
                if (_fState[f] == (byte)FactionState.Eliminated) id = f;
            if (id == 0) return false;

            if (baseIndex == -1) baseIndex = MostRemoteNeutralBase();
            if (!IsBaseIndex(baseIndex) || _bOwner[baseIndex] != Neutral || _bKind[baseIndex] != (byte)BaseKind.Standard) return false;

            // Shots of the faction that had this id before must not count for the new one.
            for (int p = 0; p < _projectiles.High; p++)
                if (_projectiles.Alive[p] != 0 && _pFaction[p] == id) _projectiles.Free(p);
            _projectileGridDirty = true;

            ActivateFaction(id, controller);
            SetOwner(baseIndex, id);
            EquipStartBase(baseIndex, id, true);
            RefreshAllVision();
            faction = id;
            return true;
        }

        private int MostRemoteNeutralBase()
        {
            int best = -1;
            float bestDistance = -1f;
            for (int b = 0; b < _baseCount; b++)
            {
                if (_bOwner[b] != Neutral || _bKind[b] != (byte)BaseKind.Standard) continue;
                float nearest = float.MaxValue;
                for (int o = 0; o < _baseCount; o++)
                    if (_bOwner[o] != Neutral) nearest = MathF.Min(nearest, Vec2.DistanceSquared(_bPos[b], _bPos[o]));
                if (nearest <= bestDistance) continue;
                bestDistance = nearest;
                best = b;
            }
            return best;
        }

        /// <summary>
        /// Server only: takes a faction out of the world, for example after its player left for good. Its units
        /// disappear and its bases turn neutral with the turrets they have. With <paramref name="regarrison"/> the
        /// missing garrison turrets are added, so the bases do not fall to the first Conqueror that passes by.
        /// </summary>
        public bool RemoveFaction(int faction, bool regarrison = true)
        {
            if (!IsAliveFaction(faction)) return false;
            for (int b = 0; b < _baseCount; b++)
            {
                if (_bOwner[b] != faction) continue;
                // Someone may be capturing this base right now. That goes on, unless the garrison comes back.
                ushort capturer = _bCapturer[b];
                float capture = _bCapture[b];
                SetOwner(b, Neutral);
                _bCapturer[b] = capturer;
                _bCapture[b] = capture;
                if (regarrison) PlaceGarrison(b);
            }
            Eliminate(faction, true);
            return true;
        }

        private void Eliminate(int faction, bool left)
        {
            for (int i = 0; i < _units.High; i++)
                if (_units.Alive[i] != 0 && _uFaction[i] == faction) RemoveUnit(i, Neutral);
            for (int b = 0; b < _baseCount; b++)
            {
                if (_bCapturer[b] != faction) continue;
                _bCapturer[b] = Neutral;
                _bCapture[b] = 0f;
            }
            _fState[faction] = (byte)FactionState.Eliminated;
            _fAlliance[faction] = 0;
            Emit(new SimEvent
            {
                Type = SimEventType.FactionEliminated, Faction = (ushort)faction, Item = left ? 1 : 0
            });
        }

        /// <summary>
        /// Server only: notes who drives a faction, for example None while its player is disconnected. The
        /// simulation treats all controllers the same, so nothing else changes.
        /// </summary>
        public bool SetController(int faction, FactionController controller)
        {
            if (!IsAliveFaction(faction) || controller > FactionController.Ai) return false;
            _fController[faction] = (byte)controller;
            return true;
        }

        // ------------------------------------------------------------------ Economy

        // Everything a faction gets from its bases, and what their queues reserve.
        private void RecomputeTotals(int faction)
        {
            ref FactionTotals totals = ref _fTotals[faction];
            totals.Bases = totals.Homes = 0;
            totals.MetalPerSecond = totals.EnergyPerSecond = 0f;
            totals.VoidPerSecond = 0f;
            totals.MetalStorage = totals.EnergyStorage = totals.VoidStorage = totals.VoidBases = 0;
            totals.PopulationCap = totals.PopulationQueued = 0;
            for (int b = 0; b < _baseCount; b++)
            {
                if (_bOwner[b] != faction) continue;
                BaseTierDef tier = _data.BaseTiers[_bTier[b]];
                totals.Bases++;
                if (IsHome(b)) totals.Homes++;
                for (int s = 0; s < StructureCount; s++)
                {
                    StructureLevelDef level = LevelOf(b, (StructureType)s);
                    totals.MetalPerSecond += level.MetalPerSecond;
                    totals.EnergyPerSecond += level.EnergyPerSecond;
                    totals.MetalStorage += level.MetalStorage;
                    totals.EnergyStorage += level.EnergyStorage;
                    if (_bKind[b] != (byte)BaseKind.Void) continue;
                    totals.VoidPerSecond += level.VoidPerSecond;
                    totals.VoidStorage += level.VoidStorage;
                }
                if (_bKind[b] == (byte)BaseKind.Void) totals.VoidBases++;
                totals.PopulationCap += tier.Population;
                if (_bBuilding[b] != 0) totals.PopulationQueued += _unitStats[_bQueue[b * QueueTypes]].Population;
            }
            totals.PopulationCap = Math.Min(totals.PopulationCap, _data.MaxPopulation);
        }

        private void UpdateEconomy()
        {
            for (int f = 1; f <= _factionCapacity; f++)
            {
                if (_fState[f] != (byte)FactionState.Alive) continue;
                ref readonly FactionTotals totals = ref _fTotals[f];
                _fStats[f].MetalEarned += Earn(ref _fMetal[f], totals.MetalPerSecond * _dt, totals.MetalStorage);
                _fStats[f].EnergyEarned += Earn(ref _fEnergy[f], totals.EnergyPerSecond * _dt, totals.EnergyStorage);
                // Nothing but a void base can hold void energy, so what no longer fits is gone.
                _fVoid[f] = Math.Min(_fVoid[f] + totals.VoidPerSecond * _dt, totals.VoidStorage);
            }
        }

        // Income stops at the cap. What is already above it (refunds, lost bases) is kept.
        private static float Earn(ref double stored, float income, int cap)
        {
            double gain = Math.Min(income, cap - stored);
            if (gain <= 0) return 0f;
            stored += gain;
            return (float)gain;
        }

        private bool TrySpend(int faction, Cost cost)
        {
            if (_fMetal[faction] < cost.Metal || _fEnergy[faction] < cost.Energy) return false;
            _fMetal[faction] -= cost.Metal;
            _fEnergy[faction] -= cost.Energy;
            _fStats[faction].MetalSpent += cost.Metal;
            _fStats[faction].EnergySpent += cost.Energy;
            return true;
        }

        private void Refund(int faction, Cost cost, float share = 1f)
        {
            _fMetal[faction] += cost.Metal * share;
            _fEnergy[faction] += cost.Energy * share;
            _fStats[faction].MetalSpent -= cost.Metal * share;
            _fStats[faction].EnergySpent -= cost.Energy * share;
        }

        /// <summary>Pays for as much of a share of the price as there is money for. Returns the share that was paid.</summary>
        private float Pay(int faction, Cost cost, float share)
        {
            double metal = cost.Metal * share, energy = cost.Energy * share, part = 1.0;
            if (metal > _fMetal[faction]) part = _fMetal[faction] / metal;
            if (energy > _fEnergy[faction]) part = Math.Min(part, _fEnergy[faction] / energy);
            _fMetal[faction] = Math.Max(0.0, _fMetal[faction] - metal * part);
            _fEnergy[faction] = Math.Max(0.0, _fEnergy[faction] - energy * part);
            _fStats[faction].MetalSpent += (float)(metal * part);
            _fStats[faction].EnergySpent += (float)(energy * part);
            return (float)(share * part);
        }

        // ------------------------------------------------------------------ Victory

        private void UpdateMatch()
        {
            for (int f = 1; f <= _factionCapacity; f++)
            {
                if (_fState[f] == (byte)FactionState.Alive && _fTotals[f].Bases == 0 && _fTotals[f].Conquerors == 0)
                    Eliminate(f, false);
            }
            if (_matchOver || _config.Match.Mode == MatchMode.Endless) return;

            int first = 0;
            bool opponents = false;
            for (int f = 1; f <= _factionCapacity; f++)
            {
                if (_fState[f] != (byte)FactionState.Alive) continue;
                if (first == 0) first = f;
                else if (!AreAllied(first, f)) opponents = true;
            }
            if (opponents) _hadOpponents = true;
            else if (_hadOpponents)
            {
                EndMatch(first);
                return;
            }
            if (_config.Match.Mode == MatchMode.Domination)
            {
                UpdateDomination();
                return;
            }
            // Home bases hold out for long or for ever, so the match is decided before the last one falls.
            if (!_data.SafeHomeBases && _data.HomeBaseHp <= 0f || !opponents) return;
            int winner = LeaderWith(_config.Match.ConquestShare);
            if (winner != 0) EndMatch(winner);
        }

        /// <summary>
        /// The side that holds at least this share of the bases that can be taken (home bases are not among them),
        /// named by one of its factions. 0 if there is none, or a tie.
        /// </summary>
        private int LeaderWith(float share)
        {
            int contestable = _baseCount;
            for (int f = 1; f <= _factionCapacity; f++) contestable -= _fTotals[f].Homes;
            if (contestable <= 0) return 0;
            int needed = Math.Max(1, (int)MathF.Ceiling(share * contestable - 1e-3f));
            int leader = 0, most = 0;
            bool tied = false;
            for (int f = 1; f <= _factionCapacity; f++)
            {
                if (_fState[f] != (byte)FactionState.Alive || (leader != 0 && AreAllied(leader, f))) continue;
                int bases = 0;
                for (int g = 1; g <= _factionCapacity; g++)
                    if (AreAllied(f, g)) bases += _fTotals[g].Bases - _fTotals[g].Homes;
                if (bases < needed || bases < most) continue;
                // With a share of half or less, several sides can hold enough. Then the largest leads, if there is one.
                tied = bases == most;
                most = bases;
                leader = f;
            }
            return tied ? 0 : leader;
        }

        private void UpdateDomination()
        {
            int leader = LeaderWith(_config.Match.DominationShare);
            int side = leader == 0 ? 0 : _fAlliance[leader] != 0 ? -_fAlliance[leader] : leader;
            if (side != _dominationSide)
            {
                _dominationSide = side;
                _dominationTicks = 0;
            }
            if (leader == 0) return;
            _dominationTicks++;
            if (_dominationTicks >= _config.Match.DominationSeconds * _config.TickRate) EndMatch(leader);
        }

        private void EndMatch(int winner)
        {
            _matchOver = true;
            _winner = winner;
            _winnerAlliance = _fAlliance[winner];
            Emit(new SimEvent { Type = SimEventType.MatchEnded, Faction = (ushort)winner, Item = _winnerAlliance });
        }

        public MatchInfo GetMatch()
        {
            int leader = 0;
            for (int f = 1; f <= _factionCapacity && leader == 0 && _dominationSide != 0; f++)
                if (IsAliveFaction(f) && (_dominationSide == f || _dominationSide == -_fAlliance[f])) leader = f;
            float needed = MathF.Max(1f, _config.Match.DominationSeconds * _config.TickRate);
            return new MatchInfo
            {
                Mode = _config.Match.Mode, IsOver = _matchOver, Winner = _winner, WinnerAlliance = _winnerAlliance,
                DominationLeader = leader, DominationProgress = MathF.Min(1f, _dominationTicks / needed),
                DominationSecondsLeft = leader != 0 ? MathF.Max(0f, (needed - _dominationTicks) / _config.TickRate) : 0f
            };
        }
    }
}
