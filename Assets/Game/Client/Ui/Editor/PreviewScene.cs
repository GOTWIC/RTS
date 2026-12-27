using System.Collections.Generic;
using Rts.Sim;
using UnityEngine;

namespace Rts.Client.Ui.Editor
{
    /// <summary>Draws the match behind the interface with the game's own models, sky and light.</summary>
    internal sealed class PreviewScene
    {
        private static readonly Bounds World = new Bounds(Vector3.zero, Vector3.one * 1e5f);

        private PreviewMatch match;
        private readonly Camera camera;
        private readonly ModelSet models = Resources.Load<ModelSet>("ModelSet");
        private readonly InstancedDrawer drawer = new InstancedDrawer();
        private readonly MapMarkers markers = new MapMarkers();
        private FogView fog;
        private float time;

        public PreviewScene(PreviewMatch match, Camera camera) { this.match = match; this.camera = camera; fog = new FogView(match.Game, match.Data); }

        public PreviewMatch Match
        {
            set
            {
                if (match == value) { return; }
                match = value;
                fog.Dispose();
                fog = new FogView(match.Game, match.Data);
            }
        }

        public void Draw()
        {
            if (models == null) { return; }
            time += 1f / 30f;
            if (match.Game.Faction == 0) { Shader.SetGlobalVector("_RtsFog", Vector4.zero); } else { fog.Update(1f, match.Units); }
            drawer.Begin(camera);
            markers.Begin();
            foreach (Asteroid a in match.Game.Asteroids)
            {
                uint hash = (uint)(a.Position.X * 131f + a.Position.Z * 17f) * 2654435761u;
                Model model = models.Asteroids.For((int)(hash >> 16 & 0xFF));
                if (model != null) { drawer.Add(model, HudState.ToWorld(a.Position), Quaternion.Euler(hash & 0xFF, hash >> 8 & 0x1FF, 0f), a.Radius / Mathf.Max(0.01f, model.Radius), Color.black, new Vector3(0f, 1f, 0f), 0f, 0f); }
            }
            for (int b = 0; b < match.Game.Bases.Length; b++)
            {
                BaseInfo info = match.Game.Bases[b].Info;
                Vector3 at = HudState.ToWorld(info.Position);
                if (!drawer.IsVisible(at, 130f)) { continue; }
                float pixel = 2f * Vector3.Distance(camera.transform.position, at) * Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad) / 1080f;
                if (!info.IsVisible)
                {
                    Model bare = models.Station(info.Kind, 1, 0), deck = models.RingOf(info.Kind, 0);
                    if (bare != null) { drawer.Add(bare, at, info.Kind == BaseKind.Standard ? Quaternion.Euler(0f, b * 47f % 360f, 0f) : Quaternion.identity, 1f, Color.grey, new Vector3(0f, 1f, 0f), 0f, 0f, -1f); }
                    if (deck != null) { drawer.Add(deck, at, Quaternion.identity, 1f, Color.grey, new Vector3(0f, 1f, 0f), 0f, 0f, -1f); }
                    BaseColors.HiddenRing(markers, info.Kind, at, match.Data.RadiusOf(info.Kind) + 6f, Mathf.Max(0.18f, pixel * 0.9f), false);
                    if (match.Selection.BaseIndex == b) { markers.Selection(at, match.Data.RadiusOf(info.Kind) + 11f, 0.6f, Color.white); }
                    continue;
                }
                Color team = BaseColors.Of(match.Game, info, match.ColorOf(info.Owner));
                Model station = models.Station(info.Kind, info.Tier, info.Owner);
                if (station != null) { drawer.Add(station, at, Quaternion.Euler(0f, b * 47f % 360f, 0f), 1f, team, new Vector3(0f, 1f, 0f), 0f, time); }
                Model ring = models.RingOf(info.Kind, info.Owner);
                if (ring != null) { drawer.Add(ring, at, Quaternion.identity, 1f, team, new Vector3(0f, 1f, 0f), 0f, time); }
                for (int s = 0; s < Rts.Sim.World.StructureCount; s++)
                {
                    Model structure = models.Structure((StructureType)s, info.LevelOf((StructureType)s));
                    if (structure == null) { continue; }
                    Vector3 offset = HudState.ToWorld(Rts.Sim.World.StructureOffset((StructureType)s, match.Data.RingOf(info.Kind)));
                    drawer.Add(structure, at + offset, Quaternion.LookRotation(offset), 1f, team, new Vector3(0f, 1f, 0f), 0f, time);
                }
                BaseColors.Rings(markers, info, at, match.Data.RadiusOf(info.Kind) + 6f, Mathf.Max(0.18f, pixel * 0.9f), team, 0.6f);
                if (match.Selection.BaseIndex == b) { markers.Selection(at, match.Data.RadiusOf(info.Kind) + 11f, 0.6f, Color.white); }
                foreach (TurretInfo turret in match.Game.Bases[b].Turrets)
                {
                    if (turret.State == TurretState.Empty) { continue; }
                    Model model = models.Turret(turret.Type, info.Owner);
                    float built = turret.State == TurretState.Building ? Mathf.Max(0.02f, turret.Progress) : 1f;
                    float yaw = Mathf.Atan2(turret.Facing.X, turret.Facing.Z) * Mathf.Rad2Deg;
                    if (model != null) { drawer.Add(model, HudState.ToWorld(turret.Position), Quaternion.identity, 1f, team, new Vector3(0f, built, 0f), yaw, time); }
                }
            }
            IReadOnlyList<UnitView> units = match.Units.Units;
            for (int i = 0; i < units.Count; i++)
            {
                UnitView u = units[i];
                Model model = models.Unit(u.Type, u.Owner);
                if (model != null) { drawer.Add(model, u.Position, Quaternion.Euler(0f, u.Yaw, u.Bank), 1f, match.ColorOf(u.Owner), new Vector3(u.Flash, 1f, 1f - u.Hp), 0f, time); }
            }
            foreach (uint id in match.Selection.Units)
            {
                if (match.Units.TryGet(id, out UnitView u)) { markers.Selection(u.Position, match.Data.Units[u.Type].Radius * 1.5f, 0.35f, new Color(0.7f, 1f, 0.8f)); }
            }
            drawer.Draw(World);
            markers.Draw(World);
        }
    }

    /// <summary>Draws at the point of the frame where the game does: what is drawn from the editor's own update gets lost.</summary>
    [AddComponentMenu("")]
    internal sealed class PreviewDriver : MonoBehaviour
    {
        public System.Action Frame;
        private void LateUpdate() => Frame?.Invoke();
    }
}
