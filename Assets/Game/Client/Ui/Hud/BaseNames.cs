using System.Collections.Generic;
using Rts.Session;
using Rts.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace Rts.Client.Ui
{
    /// <summary>The owner's name above every base on screen.</summary>
    internal sealed class BaseNames : VisualElement
    {
        private sealed class Tag
        {
            public readonly Label Label = Ui.Text("", "basename");
            public int Key = -1;
            public Color Color;
            public bool Shown = true;
        }

        private readonly HudState hud;
        private readonly List<Tag> tags = new List<Tag>();
        private Camera camera;
        private int names = -1;

        public BaseNames(HudState hud)
        {
            this.hud = hud;
            pickingMode = PickingMode.Ignore;
            this.AddClasses("basenames");
        }

        /// <summary>Every frame, once the camera stands where it will draw from.</summary>
        public void Refresh()
        {
            if (camera == null && hud.Context.Camera != null) { camera = hud.Context.Camera.GetComponent<Camera>(); }
            Rect area = contentRect;
            if (camera == null || !(area.width > 0f)) { return; }
            bool renamed = names != hud.NamesVersion;
            names = hud.NamesVersion;
            while (tags.Count < hud.Bases.Length)
            {
                var tag = new Tag();
                tags.Add(tag);
                Add(tag.Label);
            }

            // Away from the viewer along the ground, so the name stands above the station whatever way the map is turned
            Vector3 away = Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up);
            if (away.sqrMagnitude < 1e-4f) { away = camera.transform.up; }
            away.Normalize();
            for (int i = 0; i < tags.Count; i++)
            {
                BaseInfo info = hud.Bases[i].Info;
                Tag tag = tags[i];
                bool shown = info.IsExplored && info.Owner != 0;
                Vector3 at = default;
                if (shown)
                {
                    at = camera.WorldToViewportPoint(HudState.ToWorld(info.Position) + away * (hud.Data.RadiusOf(info.Kind) + 16f));
                    shown = at.z > 0f && at.x > -0.1f && at.x < 1.1f && at.y > -0.05f && at.y < 1.05f;
                }
                if (shown != tag.Shown) { tag.Shown = shown; tag.Label.Show(shown); }
                if (!shown) { continue; }
                if (renamed || tag.Key != info.Owner) { tag.Key = info.Owner; tag.Label.text = hud.TaggedNameOf(info.Owner); }
                Color color = HudState.Readable(hud.ColorOf(info));
                if (color != tag.Color) { tag.Color = color; tag.Label.style.color = color; }
                tag.Label.style.translate = new Translate(at.x * area.width, (1f - at.y) * area.height);
            }
        }
    }
}
