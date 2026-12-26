using System;
using System.Collections.Generic;
using System.Globalization;
using Rts.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace Rts.Client.Ui
{
    public enum Icon
    {
        None,
        // Units and turrets, in the order of UnitType and TurretType
        Scout, Fighter, Frigate, Artillery, Conqueror, Support,
        Missile, Laser, Flak,
        // Resources and match
        Metal, Energy, Population, Station, Clock,
        // Orders
        Move, AttackMove, Patrol, Stop, Hold, Capture, Upgrade, Rally, ClearRally,
        // Statistics
        Damage, Range, Speed, Armour, Vision, Repair, Target,
        // Interface
        Menu, Players, Chat, Close, Warning, Check, Info, ChevronRight, ChevronDown, ChevronLeft, Plus, Minus,
        Play, Resume, Host, Join, Watch, Settings, Quit, Credits, Pause, Shuffle, Skull, Send, Lock, Trophy, Help, Clan,
        // Structures
        Storage, Shield, Shipyard, Radar,
        // Special ships and bases
        VoidEnergy, Wormhole, Craft, Dreadnought, Carrier, Jammer, Stealth
    }

    /// <summary>
    /// The icon set. Everything is drawn on a 24 x 24 grid with 1.6 wide strokes. A shape is "s" (stroke) or
    /// "f" (fill), an optional opacity, a colon, and a path in the letters of SVG: M L H V Q C Z, plus
    /// "O x y r" for a circle and "A x y r from to" for an arc in degrees, clockwise from the right.
    /// </summary>
    public static class Icons
    {
        private const float StrokeWidth = 1.6f;

        private readonly struct Shape
        {
            public readonly bool Fill;
            public readonly float Opacity, Width;
            public readonly char[] Ops;
            public readonly float[] Args;

            public Shape(bool fill, float opacity, float width, char[] ops, float[] args)
            {
                Fill = fill; Opacity = opacity; Width = width; Ops = ops; Args = args;
            }
        }

        private static readonly Dictionary<Icon, Shape[]> cache = new Dictionary<Icon, Shape[]>();

        public static Icon Of(UnitType type)
        {
            switch (type)
            {
                case UnitType.HeavyFighter: return Icon.Fighter;
                case UnitType.Interceptor: return Icon.Craft;
                case UnitType.Dreadnought:
                case UnitType.SuperDreadnought: return Icon.Dreadnought;
                case UnitType.Carrier:
                case UnitType.HeavyCarrier: return Icon.Carrier;
                case UnitType.Wormhole: return Icon.Wormhole;
                case UnitType.VoidFighter: return Icon.Fighter;
                case UnitType.VoidArtillery: return Icon.Artillery;
                case UnitType.VoidDestroyer: return Icon.Frigate;
                case UnitType.Jammer: return Icon.Jammer;
                case UnitType.RadarShip: return Icon.Radar;
                case UnitType.ShieldShip: return Icon.Shield;
                case UnitType.Stealth: return Icon.Stealth;
                default: return (int)type < 6 ? Icon.Scout + (int)type : Icon.Fighter;
            }
        }

        public static Icon Of(BaseKind kind) =>
            kind == BaseKind.Capital ? Icon.Dreadnought : kind == BaseKind.Void ? Icon.VoidEnergy : kind == BaseKind.Support ? Icon.Support : Icon.Station;

        public static Icon Of(TurretType type) => (int)type < 3 ? Icon.Missile + (int)type : Icon.Laser;

        public static Icon Of(StructureType type)
        {
            switch (type)
            {
                case StructureType.Refinery: return Icon.Metal;
                case StructureType.Reactor: return Icon.Energy;
                case StructureType.Storage: return Icon.Storage;
                case StructureType.Shield: return Icon.Shield;
                case StructureType.Shipyard: return Icon.Shipyard;
                default: return Icon.Radar;
            }
        }

        private static string Source(Icon icon)
        {
            switch (icon)
            {
                // A slim dart
                case Icon.Scout: return "f:M12 1.5 L14.2 11 L21 19.5 L14.2 17.2 L12 22 L9.8 17.2 L3 19.5 L9.8 11 Z M12 7.5 L11.1 13.5 L12 15.6 L12.9 13.5 Z";
                // Swept wings with two gun pods
                case Icon.Fighter: return "f:M12 3 L14.6 11 L22 15.6 V19 L14.8 17.6 L13.8 21 H10.2 L9.2 17.6 L2 19 V15.6 L9.4 11 Z M12 8 L11 12.6 L12 14.4 L13 12.6 Z|f:M4 7.5 H5.8 V13 L4 14.2 Z|f:M20 7.5 H18.2 V13 L20 14.2 Z";
                // A broad armoured hull with two gun mounts
                case Icon.Frigate: return "f:M9.4 1.8 H14.6 L17 6.5 V17.5 L14.8 22 H9.2 L7 17.5 V6.5 Z M12 6 L10.2 7.8 L12 9.6 L13.8 7.8 Z M12 12.4 L10.2 14.2 L12 16 L13.8 14.2 Z|f:M5.6 9 L2.4 12.2 V18.6 L5.6 17.2 Z|f:M18.4 9 L21.6 12.2 V18.6 L18.4 17.2 Z";
                // One very long gun on a compact body
                case Icon.Artillery: return "f:M10.9 1.5 H13.1 V12 H10.9 Z|f:M8.9 4.4 H15.1 V6.2 H8.9 Z|f:M8.9 8 H15.1 V9.8 H8.9 Z|f:M8.4 11.8 H15.6 L20.4 16.6 V20.4 L16 19 L14.6 22.4 H9.4 L8 19 L3.6 20.4 V16.6 Z M12 14.2 L10.4 16.4 L12 18.6 L13.6 16.4 Z";
                // Two claws in front of a heavy body
                case Icon.Conqueror: return "f:M7.6 12 H16.4 L19.4 15 V19 L17 22.4 H7 L4.6 19 V15 Z M9 15 V18.6 H15 V15 Z|f:M6.8 10.8 L3.6 13 C1.4 8.6 3.2 3.4 8.6 1.6 L9.6 4.2 C6.6 5.4 5.6 7.8 6.8 10.8 Z|f:M17.2 10.8 L20.4 13 C22.6 8.6 20.8 3.4 15.4 1.6 L14.4 4.2 C17.4 5.4 18.4 7.8 17.2 10.8 Z|f:O 12 7.8 1.7";
                // A repair ring around a cross
                case Icon.Support: return "s2:O 12 13.4 7.6|f:M10.7 9.4 H13.3 V12.1 H16 V14.7 H13.3 V17.4 H10.7 V14.7 H8 V12.1 H10.7 Z|f:M12 1.2 L15 5.2 H9 Z";

                case Icon.Missile: return "s:M4 21 H20|f:M6.4 18.6 L8 9 C8.2 6 9 4 10 2.6 C11 4 11.6 6 11.4 9 L10.6 18.6 Z|f:M13.6 18.6 L14 9 C14.2 6 15 4 16 2.6 C17 4 17.6 6 17.4 9 L17.8 18.6 Z";
                case Icon.Laser: return "s:M4 21 H20|f:M8 18.6 L9.4 12.4 H14.6 L16 18.6 Z|s:M12 10.4 V2|s.55:M7.2 9.4 L5 5.2|s.55:M16.8 9.4 L19 5.2";
                case Icon.Flak: return "s:M4 21 H20|f:M7.6 18.6 V14.6 H16.4 V18.6 Z|f:M8.2 12.8 V7.6 H10 V12.8 Z|f:M11.1 12.8 V5.6 H12.9 V12.8 Z|f:M14 12.8 V7.6 H15.8 V12.8 Z|f.6:O 6 4.6 1.2|f.6:O 12 2.6 1.2|f.6:O 18 4.6 1.2";

                // Two tanks and a crate
                case Icon.Storage: return "s:M4 8 C4 5.6 10.4 5.6 10.4 8 V20 H4 Z M13.6 12.4 H20.6 V20 H13.6 Z|s.55:M4 12 H10.4 M4 16 H10.4 M17.1 12.4 V20|s:M2 22 H22";
                // A dome over a generator
                case Icon.Shield: return "s:M2.6 18.4 C2.6 6 21.4 6 21.4 18.4|s.5:M6.8 18.4 C6.8 10.6 17.2 10.6 17.2 18.4|f:M10 14.6 H14 V20 H10 Z|s:M2 21.4 H22";
                // A crane over a hull
                case Icon.Shipyard: return "s:M5 21.6 V3.6 H20.4 M5 8.6 L10 3.6|s.6:M16.6 3.6 V9.4|f:M9.4 12 H19.6 L22.4 15 L19.6 18 H9.4 Z|s:M2 21.6 H22";
                case Icon.Radar: return "s:M4.6 5.4 C3 12.4 9.6 18.8 16.6 17.4 Z|s:M10.6 11.4 L15.4 6.6|f:O 16.4 5.6 1.8|s:M9.6 17 L7.4 21.6 H15.4 L13.4 17.6|s.5:M19.4 2.4 C22 5 22 8 20.4 10";

                // A dark star with a broken ring
                case Icon.VoidEnergy: return "f:M12 5 L14 10 L19 12 L14 14 L12 19 L10 14 L5 12 L10 10 Z|s:A 12 12 9.4 20 160|s:A 12 12 9.4 200 340";
                case Icon.Wormhole: return "s:O 12 12 9.4|s.6:O 12 12 6|f:O 12 12 2.6";
                case Icon.Craft: return "f:M12 4 L14 11 L20 17 L13.6 16.4 L12 20 L10.4 16.4 L4 17 L10 11 Z";
                case Icon.Dreadnought: return "f:M12 1 L15 5 V9 L17.6 11 V19 L15 23 H9 L6.4 19 V11 L9 9 V5 Z M12 6 L10.6 8 L12 10 L13.4 8 Z M12 12 L10.6 14 L12 16 L13.4 14 Z|f:M4.8 12 L2.8 13.6 V18 L4.8 17 Z|f:M19.2 12 L21.2 13.6 V18 L19.2 17 Z";
                case Icon.Carrier: return "f:M7 2 H15 V7 H19 V18 L16 22 H8 L5 18 V5 Z M10 5 V19 H12.6 V5 Z";
                case Icon.Jammer: return "f:O 12 12 2.4|s:M7.4 7.4 C4.8 10 4.8 14 7.4 16.6 M16.6 7.4 C19.2 10 19.2 14 16.6 16.6|s.6:M4 4 C-0.4 8.4 -0.4 15.6 4 20 M20 4 C24.4 8.4 24.4 15.6 20 20|s:M4 20 L20 4";
                case Icon.Stealth: return "f:M12 3 L22 18 L16.4 16.6 L14 20 L12 17.4 L10 20 L7.6 16.6 L2 18 Z M12 8.4 L10 13 H14 Z";

                case Icon.Metal: return "f:M7.6 5 H16.4 L21.4 18.4 H2.6 Z M9.3 7.4 L6.1 16 H17.9 L14.7 7.4 Z|f.45:M9.3 7.4 H14.7 L17.9 16 H6.1 Z|s:M2.6 21 H21.4";
                case Icon.Energy: return "f:M14.4 1.8 L4.6 13.6 H11 L9.4 22.2 L19.4 10 H12.8 Z";
                case Icon.Population: return "f:M12 2.4 L17 9 L12 7.2 L7 9 Z|f:M12 8.8 L19 16 L12 13.6 L5 16 Z|f.55:M12 15.2 L20.6 22 L12 19.8 L3.4 22 Z";
                case Icon.Station: return "s:O 12 12 8.4|f:O 12 12 3.4|s:M12 3.6 V8.4 M12 15.6 V20.4 M3.6 12 H8.4 M15.6 12 H20.4";
                case Icon.Clock: return "s:O 12 12 9|s:M12 6.6 V12 L15.8 14.2";

                case Icon.Move: return "s:M12 21 V5|s:M5.6 11.2 L12 4.6 L18.4 11.2";
                case Icon.AttackMove: return "s:O 12 12 7|s:M12 1.8 V7.4 M12 16.6 V22.2 M1.8 12 H7.4 M16.6 12 H22.2|f:O 12 12 1.7";
                case Icon.Patrol: return "s:M4 9.4 C5 5.6 8.2 3.8 12 3.8 C15.4 3.8 18.2 5.4 19.6 8.2|s:M20.4 3.4 V8.8 H15|s:M20 14.6 C19 18.4 15.8 20.2 12 20.2 C8.6 20.2 5.8 18.6 4.4 15.8|s:M3.6 20.6 V15.2 H9";
                case Icon.Stop: return "s:M8.3 3 H15.7 L21 8.3 V15.7 L15.7 21 H8.3 L3 15.7 V8.3 Z|f:M9 9 H15 V15 H9 Z";
                case Icon.Hold: return "s:M12 2.8 L19.8 5.6 V11.4 C19.8 16.2 16.8 19.6 12 21.4 C7.2 19.6 4.2 16.2 4.2 11.4 V5.6 Z|f:M9 8.6 H11 V15.2 H9 Z M13 8.6 H15 V15.2 H13 Z";
                case Icon.Capture: return "s:M5.4 2.6 V21.6|f:M7.4 4 C10.4 2.6 12.6 5.6 19.6 4 L17 8.8 L19.6 13.4 C12.6 15 10.4 12 7.4 13.4 Z";
                case Icon.Upgrade: return "s:M5.4 12 L12 5.4 L18.6 12|s:M5.4 18.6 L12 12 L18.6 18.6";
                case Icon.Rally: return "f:M12 2 C7.8 2 4.8 5 4.8 8.9 C4.8 13.4 9 16 12 21.4 C15 16 19.2 13.4 19.2 8.9 C19.2 5 16.2 2 12 2 Z M12 6 C13.7 6 15 7.3 15 9 C15 10.7 13.7 12 12 12 C10.3 12 9 10.7 9 9 C9 7.3 10.3 6 12 6 Z";
                case Icon.ClearRally: return "f.55:M12 2 C7.8 2 4.8 5 4.8 8.9 C4.8 13.4 9 16 12 21.4 C15 16 19.2 13.4 19.2 8.9 C19.2 5 16.2 2 12 2 Z M12 6 C13.7 6 15 7.3 15 9 C15 10.7 13.7 12 12 12 C10.3 12 9 10.7 9 9 C9 7.3 10.3 6 12 6 Z|s2:M3.4 3.4 L20.6 20.6";

                case Icon.Damage: return "f:M12 1.6 L14.2 8.2 L20.4 5 L17 11 L22.4 13.4 L16.4 15 L18.4 21.4 L12.8 17.6 L8.6 22.4 L8.4 16.2 L1.8 16.6 L6.8 12.2 L3 6.6 L9.4 8.6 Z";
                case Icon.Range: return "s:M3 20.6 L20.4 3.4|s:M3.2 14.4 V20.6 H9.4|s:M14.4 3.4 H20.6 V9.6";
                case Icon.Speed: return "s:M4 5 L10.6 12 L4 19|s:M12.6 5 L19.2 12 L12.6 19";
                case Icon.Armour: return "s:M12 2.8 L19.8 5.6 V11.4 C19.8 16.2 16.8 19.6 12 21.4 C7.2 19.6 4.2 16.2 4.2 11.4 V5.6 Z";
                case Icon.Vision:
                case Icon.Watch: return "s:M2 12 C5 7.4 8.4 5.4 12 5.4 C15.6 5.4 19 7.4 22 12 C19 16.6 15.6 18.6 12 18.6 C8.4 18.6 5 16.6 2 12 Z|f:O 12 12 3";
                case Icon.Repair: return "f:M9.8 3.4 H14.2 V9.8 H20.6 V14.2 H14.2 V20.6 H9.8 V14.2 H3.4 V9.8 H9.8 Z";
                case Icon.Target: return "s:O 12 12 8.4|f:O 12 12 3";

                case Icon.Menu: return "s:M3.6 6 H20.4 M3.6 12 H20.4 M3.6 18 H20.4";
                case Icon.Players: return "f:O 9 8 3.6|f:M2 20.4 C2 15.8 5 13.4 9 13.4 C13 13.4 16 15.8 16 20.4 Z|f.55:O 16.8 8.6 2.9|f.55:M17.8 20.4 H22.2 C22.2 16.4 20.2 13.6 16.4 13.4 C17.6 15 17.9 17.4 17.8 20.4 Z";
                case Icon.Clan: return "f:M5 2.4 H19 V21.6 L12 17 L5 21.6 Z M12 5.6 L8 9.4 V12.6 L12 8.8 L16 12.6 V9.4 Z";
                case Icon.Chat: return "s:M3 4.4 H21 V16.4 H11.6 L6.6 20.6 V16.4 H3 Z|s.6:M7 8.6 H17 M7 12.2 H13.6";
                case Icon.Close: return "s:M5.4 5.4 L18.6 18.6 M18.6 5.4 L5.4 18.6";
                case Icon.Warning: return "s:M12 3 L22 20.4 H2 Z|s:M12 9.4 V14.2|f:O 12 17.2 1.1";
                case Icon.Check: return "s2:M4.4 12.6 L9.8 18 L19.8 6.6";
                case Icon.Info: return "s:O 12 12 9.2|s:M12 11 V17|f:O 12 7.5 1.2";
                case Icon.Help: return "s:O 12 12 9.2|s:M9 9.4 C9 7.4 10.4 6.4 12 6.4 C13.8 6.4 15 7.6 15 9.2 C15 11.4 12 11.6 12 14|f:O 12 17.2 1.1";
                case Icon.ChevronRight: return "s:M9 5 L16 12 L9 19";
                case Icon.ChevronLeft: return "s:M15 5 L8 12 L15 19";
                case Icon.ChevronDown: return "s:M5 9 L12 16 L19 9";
                case Icon.Plus: return "s:M12 4 V20 M4 12 H20";
                case Icon.Minus: return "s:M4 12 H20";

                case Icon.Play: return "f:M6.4 3.4 L20 12 L6.4 20.6 Z";
                case Icon.Resume: return "s:M5.6 7.4 C7.2 4.8 9.6 3.6 12.4 3.6 C17 3.6 20.6 7.2 20.6 12 C20.6 16.8 17 20.4 12.4 20.4 C8.6 20.4 5.4 18 4.2 14.6|s:M4.6 2.8 V8.4 H10.2|f:M10.4 8.6 L16 12 L10.4 15.4 Z";
                case Icon.Host: return "s:O 12 12 9.2|s:M2.8 12 H21.2|s:M12 2.8 C8.8 5.4 7.8 8.6 7.8 12 C7.8 15.4 8.8 18.6 12 21.2 C15.2 18.6 16.2 15.4 16.2 12 C16.2 8.6 15.2 5.4 12 2.8 Z";
                case Icon.Join: return "s:M13 3.4 H20.6 V20.6 H13|s:M3 12 H15|s:M10.4 7 L15.4 12 L10.4 17";
                case Icon.Settings: return "s:M3 6.4 H12.4 M17.6 6.4 H21|s:O 15 6.4 2.4|s:M3 12 H5.4 M10.6 12 H21|s:O 8 12 2.4|s:M3 17.6 H13.4 M18.6 17.6 H21|s:O 16 17.6 2.4";
                case Icon.Quit: return "s:M12 2.8 V11.6|s:M7 5.6 C4.6 7.2 3.4 9.6 3.4 12.4 C3.4 17.2 7.2 21 12 21 C16.8 21 20.6 17.2 20.6 12.4 C20.6 9.6 19.4 7.2 17 5.6";
                case Icon.Credits: return "f:M12 2.4 L14.8 8.6 L21.6 9.4 L16.6 14 L18 20.8 L12 17.4 L6 20.8 L7.4 14 L2.4 9.4 L9.2 8.6 Z";
                case Icon.Pause: return "f:M6.4 4 H10 V20 H6.4 Z|f:M14 4 H17.6 V20 H14 Z";
                case Icon.Shuffle: return "s:M3 7 H7.4 L15.6 17 H20.6|s:M3 17 H7.4 L9.6 14.4 M13.4 9.6 L15.6 7 H20.6|s:M17.8 4 L21 7 L17.8 10|s:M17.8 14 L21 17 L17.8 20";
                case Icon.Skull: return "f:M12 2.4 C6.6 2.4 3.4 6 3.4 10.6 C3.4 13.6 4.8 15.6 7 16.8 V21 H17 V16.8 C19.2 15.6 20.6 13.6 20.6 10.6 C20.6 6 17.4 2.4 12 2.4 Z M8.6 9 L11 11.4 L8.6 13.8 L6.2 11.4 Z M15.4 9 L17.8 11.4 L15.4 13.8 L13 11.4 Z";
                case Icon.Send: return "f:M2.6 4 L21.6 12 L2.6 20 L5.6 13 L13 12 L5.6 11 Z";
                case Icon.Lock: return "s:M7.4 10.6 V7.4 C7.4 4.8 9.4 2.8 12 2.8 C14.6 2.8 16.6 4.8 16.6 7.4 V10.6|f:M4.6 10.4 H19.4 V21.2 H4.6 Z M11 14 V17.6 H13 V14 Z";
                case Icon.Trophy: return "f:M7 2.8 H17 V9 C17 12 15 14.2 12 14.2 C9 14.2 7 12 7 9 Z|s:M7 5 H3.4 C3.4 8.4 4.8 10.2 7.6 10.6 M17 5 H20.6 C20.6 8.4 19.2 10.2 16.4 10.6|s:M12 14 V18.6|f:M7.4 18.4 H16.6 V21.4 H7.4 Z";
                default: return "";
            }
        }

        /// <summary>Draws an icon into a square.</summary>
        public static void Draw(Painter2D p, Icon icon, Rect area, Color color)
        {
            if (icon == Icon.None || area.width <= 0f) { return; }
            if (!cache.TryGetValue(icon, out Shape[] shapes)) { cache[icon] = shapes = Parse(Source(icon)); }
            float scale = Mathf.Min(area.width, area.height) / 24f;
            Vector2 origin = area.center - new Vector2(12f, 12f) * scale;

            foreach (Shape shape in shapes)
            {
                Color c = color;
                c.a *= shape.Opacity;
                p.BeginPath();
                Trace(p, shape, origin, scale);
                if (shape.Fill)
                {
                    p.fillColor = c;
                    p.Fill(FillRule.OddEven);
                }
                else
                {
                    p.strokeColor = c;
                    // Thin lines vanish when small and look coarse when large
                    p.lineWidth = Mathf.Max(1f, shape.Width * Mathf.Min(scale, Mathf.Sqrt(scale)));
                    p.lineCap = LineCap.Butt;
                    p.lineJoin = LineJoin.Miter;
                    p.Stroke();
                }
            }
        }

        private static void Trace(Painter2D p, in Shape shape, Vector2 o, float s)
        {
            float[] a = shape.Args;
            int i = 0;
            Vector2 at = default;
            foreach (char op in shape.Ops)
            {
                switch (op)
                {
                    case 'M': at = new Vector2(a[i], a[i + 1]); i += 2; p.MoveTo(o + at * s); break;
                    case 'L': at = new Vector2(a[i], a[i + 1]); i += 2; p.LineTo(o + at * s); break;
                    case 'H': at.x = a[i++]; p.LineTo(o + at * s); break;
                    case 'V': at.y = a[i++]; p.LineTo(o + at * s); break;
                    case 'Q':
                        p.QuadraticCurveTo(o + new Vector2(a[i], a[i + 1]) * s, o + new Vector2(a[i + 2], a[i + 3]) * s);
                        at = new Vector2(a[i + 2], a[i + 3]); i += 4; break;
                    case 'C':
                        p.BezierCurveTo(o + new Vector2(a[i], a[i + 1]) * s, o + new Vector2(a[i + 2], a[i + 3]) * s, o + new Vector2(a[i + 4], a[i + 5]) * s);
                        at = new Vector2(a[i + 4], a[i + 5]); i += 6; break;
                    case 'O':
                        p.MoveTo(o + new Vector2(a[i] + a[i + 2], a[i + 1]) * s);
                        p.Arc(o + new Vector2(a[i], a[i + 1]) * s, a[i + 2] * s, 0f, 360f);
                        p.ClosePath(); i += 3; break;
                    case 'A': p.Arc(o + new Vector2(a[i], a[i + 1]) * s, a[i + 2] * s, a[i + 3], a[i + 4]); i += 5; break;
                    case 'Z': p.ClosePath(); break;
                }
            }
        }

        private static Shape[] Parse(string source)
        {
            if (source.Length == 0) { return Array.Empty<Shape>(); }
            string[] parts = source.Split('|');
            var shapes = new Shape[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                int colon = parts[i].IndexOf(':');
                string head = parts[i].Substring(0, colon);
                float width = StrokeWidth, opacity = 1f;
                if (head.Length > 1)
                {
                    float value = float.Parse(head.Substring(1), CultureInfo.InvariantCulture);
                    if (value < 1f) { opacity = value; } else { width = value; }
                }
                var ops = new List<char>();
                var args = new List<float>();
                ParsePath(parts[i], colon + 1, ops, args);
                shapes[i] = new Shape(head[0] == 'f', opacity, width, ops.ToArray(), args.ToArray());
            }
            return shapes;
        }

        private static void ParsePath(string s, int at, List<char> ops, List<float> args)
        {
            while (at < s.Length)
            {
                char c = s[at];
                if (char.IsLetter(c)) { ops.Add(c); at++; continue; }
                if (c == ' ') { at++; continue; }
                int start = at;
                while (at < s.Length && s[at] != ' ' && !char.IsLetter(s[at])) { at++; }
                args.Add(float.Parse(s.Substring(start, at - start), CultureInfo.InvariantCulture));
            }
        }
    }

    /// <summary>Shows one icon in the text colour of its element.</summary>
    public sealed class IconView : VisualElement
    {
        private Icon icon;
        private Color? tint;
        private Color drawn;

        public IconView(Icon icon = Icon.None, string classes = null)
        {
            pickingMode = PickingMode.Ignore;
            this.icon = icon;
            AddToClassList("icon");
            this.AddClasses(classes);
            generateVisualContent += Draw;
            // A colour change alone does not redraw custom content
            RegisterCallback<CustomStyleResolvedEvent>(_ => { if (resolvedStyle.color != drawn) { MarkDirtyRepaint(); } });
        }

        public Icon Icon
        {
            get => icon;
            set { if (icon != value) { icon = value; MarkDirtyRepaint(); } }
        }

        /// <summary>Overrides the text colour, for player colours.</summary>
        public Color? Tint
        {
            get => tint;
            set { if (tint != value) { tint = value; MarkDirtyRepaint(); } }
        }

        private void Draw(MeshGenerationContext context)
        {
            drawn = resolvedStyle.color;
            Icons.Draw(context.painter2D, icon, contentRect, tint ?? drawn);
        }
    }
}
