using System;
using System.Collections.Generic;
using Rts.Session;
using Rts.Sim;
using Unity.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Rts.Client.Ui
{
    /// <summary>Converts between places in the world and places on the minimap. North (+Z) is up.</summary>
    internal static class MapSpace
    {
        public static Vector2 ToMap(float x, float z, float half, Rect area) =>
            new Vector2(area.x + (x + half) / (2f * half) * area.width, area.y + (half - z) / (2f * half) * area.height);

        public static Vector3 ToWorld(Vector2 point, float half, Rect area)
        {
            float x = Mathf.Clamp01((point.x - area.x) / area.width), y = Mathf.Clamp01((point.y - area.y) / area.height);
            return new Vector3(x * 2f * half - half, 0f, half - y * 2f * half);
        }

        /// <summary>Cuts a line to the area. False when nothing of it is inside.</summary>
        public static bool Clip(ref Vector2 a, ref Vector2 b, Rect area)
        {
            float from = 0f, to = 1f;
            Vector2 d = b - a;
            if (!Edge(-d.x, a.x - area.xMin, ref from, ref to) || !Edge(d.x, area.xMax - a.x, ref from, ref to) ||
                !Edge(-d.y, a.y - area.yMin, ref from, ref to) || !Edge(d.y, area.yMax - a.y, ref from, ref to)) { return false; }
            Vector2 start = a;
            a = start + d * from;
            b = start + d * to;
            return true;
        }

        private static bool Edge(float p, float q, ref float from, ref float to)
        {
            if (Mathf.Approximately(p, 0f)) { return q >= 0f; }
            float r = q / p;
            if (p < 0f) { if (r > to) { return false; } if (r > from) { from = r; } }
            else { if (r < from) { return false; } if (r < to) { to = r; } }
            return true;
        }
    }

    /// <summary>
    /// The map in the corner. Four layers that redraw only when they have to: fog (a small shader pass, 4 times a
    /// second), bases (when one changes), ships (one mesh, 10 times a second) and the camera view (when it moves).
    /// </summary>
    internal sealed class Minimap : VisualElement
    {
        private struct Ping { public Vector3 At; public float Start; public Color Color; }

        private const float PingSeconds = 2.4f;
        private const int FogSize = 256, MaxDots = 4000;

        private readonly HudState hud;
        private readonly VisualElement area, fogLayer, baseLayer, unitLayer, viewLayer, pingLayer;
        private readonly List<Ping> pings = new List<Ping>();
        private readonly Vector3[] corners = new Vector3[4];
        private RenderTexture fog;
        private Material fogMaterial;
        private float nextFog, nextUnits, nextBases;
        private bool basesDirty = true, dragging;
        private Vector3 lastFocus;
        private float lastZoom = -1f;
        private int lastWidth, lastHeight;

        public Minimap(HudState hud)
        {
            this.hud = hud;
            this.AddClasses("panel minimap");
            fogLayer = Layer("minimap__fog", null);
            VisualElement grid = Layer(null, DrawGrid);
            baseLayer = Layer(null, DrawBases);
            unitLayer = Layer(null, DrawUnits);
            viewLayer = Layer(null, DrawView);
            pingLayer = Layer(null, DrawPings);
            area = new VisualElement().AddClasses("minimap__area").With(fogLayer, grid, unitLayer, baseLayer, viewLayer, pingLayer);
            Add(area);

            area.RegisterCallback<PointerDownEvent>(OnDown);
            area.RegisterCallback<PointerMoveEvent>(e => { if (dragging && area.HasPointerCapture(e.pointerId)) { hud.LookAt(WorldAt(e.localPosition)); } });
            area.RegisterCallback<PointerUpEvent>(e => { if (area.HasPointerCapture(e.pointerId)) { area.ReleasePointer(e.pointerId); } e.StopPropagation(); });
            area.RegisterCallback<PointerCaptureOutEvent>(_ => dragging = false);
            hud.Game.BaseChanged += OnBaseChanged;
            hud.Game.PlayersChanged += OnPlayersChanged;
        }

        private static VisualElement Layer(string classes, Action<MeshGenerationContext> draw)
        {
            VisualElement layer = Ui.Box("minimap__layer").AddClasses(classes);
            if (draw != null) { layer.generateVisualContent += draw; }
            return layer;
        }

        public void Dispose()
        {
            hud.Game.BaseChanged -= OnBaseChanged;
            hud.Game.PlayersChanged -= OnPlayersChanged;
            if (fog != null) { fog.Release(); UnityEngine.Object.Destroy(fog); }
            if (fogMaterial != null) { UnityEngine.Object.Destroy(fogMaterial); }
        }

        private void OnBaseChanged(int index) => basesDirty = true;
        private void OnPlayersChanged() => basesDirty = true;
        private float Half => hud.Game.MapHalfSize;
        private Vector3 WorldAt(Vector2 local) => MapSpace.ToWorld(local, Half, area.contentRect);

        private void OnDown(PointerDownEvent e)
        {
            e.StopPropagation();
            Vector3 world = WorldAt(e.localPosition);
            OrderMode pending = hud.Context.PendingOrder;
            if (e.button == 1 || (e.button == 0 && pending != OrderMode.Default))
            {
                hud.OrderAt(world, e.button == 1 && pending == OrderMode.Default ? OrderMode.Default : pending, e.shiftKey);
                if (!e.shiftKey) { hud.Context.PendingOrder = OrderMode.Default; }
                if (!hud.Selection.IsEmpty) { AddPing(world, new Color(0.62f, 0.86f, 0.70f)); }
                return;
            }
            if (e.button != 0) { return; }
            dragging = true;
            area.CapturePointer(e.pointerId);
            hud.LookAt(world);
        }

        public void AddPing(Vector3 at, Color color)
        {
            // Repeated hits in one place are one ping
            for (int i = 0; i < pings.Count; i++)
            {
                if ((pings[i].At - at).sqrMagnitude < Half * Half * 0.012f && Time.unscaledTime - pings[i].Start < PingSeconds) { return; }
            }
            if (pings.Count >= 6) { pings.RemoveAt(0); }
            pings.Add(new Ping { At = at, Start = Time.unscaledTime, Color = color });
        }

        public void Refresh()
        {
            float now = Time.unscaledTime;
            if (now >= nextFog) { nextFog = now + 0.25f; RefreshFog(); }
            if (now >= nextUnits) { nextUnits = now + 0.1f; unitLayer.MarkDirtyRepaint(); }
            if (basesDirty && now >= nextBases) { nextBases = now + 0.2f; basesDirty = false; baseLayer.MarkDirtyRepaint(); }
            RefreshView();
            if (pings.Count == 0) { return; }
            pings.RemoveAll(Expired);
            pingLayer.MarkDirtyRepaint();
        }

        private static readonly Predicate<Ping> Expired = p => Time.unscaledTime - p.Start > PingSeconds;

        private void RefreshFog()
        {
            Texture source = hud.Context.FogTexture;
            if (source == null) { return; }
            if (fogMaterial == null)
            {
                Shader shader = Resources.Load<Shader>("Ui/MinimapFog");
                if (shader == null || !shader.isSupported) { return; }
                fogMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                fog = new RenderTexture(FogSize, FogSize, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "Minimap fog", hideFlags = HideFlags.HideAndDontSave };
                fogLayer.style.backgroundImage = new StyleBackground(Background.FromRenderTexture(fog));
            }
            Graphics.Blit(source, fog, fogMaterial);
            fogLayer.MarkDirtyRepaint();
        }

        private void RefreshView()
        {
            RtsCamera camera = hud.Context.Camera;
            if (camera == null) { return; }
            int w = Screen.width, h = Screen.height;
            if (UiRoot.PreviewTarget != null) { w = UiRoot.PreviewTarget.width; h = UiRoot.PreviewTarget.height; }
            if (camera.Focus == lastFocus && camera.ZoomFraction == lastZoom && w == lastWidth && h == lastHeight) { return; }
            lastFocus = camera.Focus;
            lastZoom = camera.ZoomFraction;
            lastWidth = w;
            lastHeight = h;
            bool ok = camera.TryGetGroundPoint(new Vector2(0, 0), out corners[0]) & camera.TryGetGroundPoint(new Vector2(0, h), out corners[1]) &
                      camera.TryGetGroundPoint(new Vector2(w, h), out corners[2]) & camera.TryGetGroundPoint(new Vector2(w, 0), out corners[3]);
            viewLayer.Show(ok);
            if (ok) { viewLayer.MarkDirtyRepaint(); }
        }

        private void DrawGrid(MeshGenerationContext context)
        {
            Rect r = context.visualElement.contentRect;
            Painter2D p = context.painter2D;
            p.lineWidth = 1f;
            p.strokeColor = new Color(0.72f, 0.84f, 0.95f, 0.07f);
            p.BeginPath();
            for (int i = 1; i < 4; i++)
            {
                float x = Mathf.Round(r.width * i / 4f) + 0.5f, y = Mathf.Round(r.height * i / 4f) + 0.5f;
                p.MoveTo(new Vector2(x, 0f)); p.LineTo(new Vector2(x, r.height));
                p.MoveTo(new Vector2(0f, y)); p.LineTo(new Vector2(r.width, y));
            }
            p.Stroke();
            // Asteroids are part of the map and never change
            p.fillColor = new Color(0.62f, 0.68f, 0.74f, 0.20f);
            float scale = r.width / (2f * Half);
            foreach (Asteroid asteroid in hud.Game.Asteroids)
            {
                float radius = asteroid.Radius * scale;
                if (radius < 0.45f) { continue; }
                p.BeginPath();
                p.Arc(MapSpace.ToMap(asteroid.Position.X, asteroid.Position.Z, Half, r), Mathf.Max(0.8f, radius), 0f, 360f);
                p.Fill();
            }
        }

        private void DrawBases(MeshGenerationContext context)
        {
            Rect r = context.visualElement.contentRect;
            Painter2D p = context.painter2D;
            // Own ones last, so nothing covers them
            for (int pass = 0; pass < 3; pass++)
            {
                foreach (BaseView view in hud.Bases)
                {
                    BaseInfo info = view.Info;
                    Relation side = info.IsExplored ? hud.RelationTo(info.Owner) : Relation.Neutral;
                    int layer = side == Relation.Neutral ? 0 : side == Relation.Own ? 2 : 1;
                    if (layer != pass) { continue; }
                    Vector2 at = MapSpace.ToMap(info.Position.X, info.Position.Z, Half, r);
                    if (info.Kind != BaseKind.Standard)
                    {
                        p.strokeColor = BaseLayout.ColorOf(info.Kind);
                        p.lineWidth = 1.6f;
                        p.BeginPath();
                        p.Arc(at, info.IsExplored ? 7.4f : 4.4f, 0f, 360f);
                        p.ClosePath();
                        p.Stroke();
                    }
                    if (!info.IsExplored)
                    {
                        p.fillColor = new Color(0.62f, 0.68f, 0.74f, 0.35f);
                        p.BeginPath();
                        p.Arc(at, 1.5f, 0f, 360f);
                        p.Fill();
                        continue;
                    }
                    float size = 3.4f + info.Tier * 0.7f;
                    if (side != Relation.Neutral) { RelationMark.Draw(p, at, size + 1.5f, side, new Color(0.02f, 0.03f, 0.05f, 0.9f)); }
                    Color color = hud.ColorOf(info);
                    if (side == Relation.Neutral) { color = new Color(0.72f, 0.77f, 0.82f, 0.85f); size *= 0.85f; }
                    if (!info.IsVisible && side != Relation.Neutral) { color = Color.Lerp(color, new Color(0.25f, 0.28f, 0.32f), 0.4f); }
                    RelationMark.Draw(p, at, size, side, color);
                    if (info.IsHome)
                    {
                        p.strokeColor = color;
                        p.lineWidth = 1.4f;
                        p.BeginPath();
                        p.Arc(at, size + 3.2f, 0f, 360f);
                        p.ClosePath();
                        p.Stroke();
                    }
                }
            }
        }

        // One quad per ship in a single mesh
        private void DrawUnits(MeshGenerationContext context)
        {
            IReadOnlyList<UnitView> units = hud.Context.Units.Units;
            int count = Mathf.Min(units.Count, MaxDots);
            if (count == 0) { return; }
            context.AllocateTempMesh(count * 4, count * 6, out NativeSlice<Vertex> vertices, out NativeSlice<ushort> indices);
            Rect r = context.visualElement.contentRect;
            float half = Half;
            int lastOwner = -1;
            Color32 color = default;
            for (int i = 0; i < count; i++)
            {
                UnitView unit = units[i];
                if (unit.Owner != lastOwner) { lastOwner = unit.Owner; color = HudState.Readable(hud.ColorOf(unit.Owner)); }
                Vector2 at = MapSpace.ToMap(unit.Position.x, unit.Position.z, half, r);
                bool selected = hud.Selection.Contains(unit.Id);
                float s = selected ? 1.6f : 1.15f;
                Color32 tint = selected ? new Color32(255, 255, 255, 255) : color;
                int v = i * 4, t = i * 6;
                vertices[v] = Corner(at.x - s, at.y - s, tint);
                vertices[v + 1] = Corner(at.x + s, at.y - s, tint);
                vertices[v + 2] = Corner(at.x + s, at.y + s, tint);
                vertices[v + 3] = Corner(at.x - s, at.y + s, tint);
                indices[t] = (ushort)v;
                indices[t + 1] = (ushort)(v + 1);
                indices[t + 2] = (ushort)(v + 2);
                indices[t + 3] = (ushort)v;
                indices[t + 4] = (ushort)(v + 2);
                indices[t + 5] = (ushort)(v + 3);
            }
            context.DrawMesh(vertices, indices);
        }

        private static Vertex Corner(float x, float y, Color32 color) => new Vertex { position = new Vector3(x, y, Vertex.nearZ), tint = color };

        private void DrawView(MeshGenerationContext context)
        {
            Rect r = context.visualElement.contentRect;
            Painter2D p = context.painter2D;
            p.lineWidth = 1.25f;
            p.strokeColor = new Color(0.95f, 0.97f, 1f, 0.85f);
            for (int i = 0; i < 4; i++)
            {
                Vector3 from = corners[i], to = corners[(i + 1) % 4];
                Vector2 a = MapSpace.ToMap(from.x, from.z, Half, r), b = MapSpace.ToMap(to.x, to.z, Half, r);
                if (!MapSpace.Clip(ref a, ref b, r)) { continue; }
                p.BeginPath();
                p.MoveTo(a);
                p.LineTo(b);
                p.Stroke();
            }
        }

        private void DrawPings(MeshGenerationContext context)
        {
            Rect r = context.visualElement.contentRect;
            Painter2D p = context.painter2D;
            foreach (Ping ping in pings)
            {
                float age = (Time.unscaledTime - ping.Start) / PingSeconds;
                if (age > 1f) { continue; }
                Vector2 at = MapSpace.ToMap(ping.At.x, ping.At.z, Half, r);
                float wave = age * 2f % 1f;
                Color color = ping.Color;
                color.a = (1f - wave) * Mathf.Clamp01((1f - age) * 3f);
                p.lineWidth = 1.5f;
                p.strokeColor = color;
                p.BeginPath();
                p.Arc(at, Mathf.Lerp(16f, 4f, wave), 0f, 360f);
                p.Stroke();
            }
        }
    }
}
