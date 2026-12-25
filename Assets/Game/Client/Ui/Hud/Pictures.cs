using System;
using System.Collections.Generic;
using Rts.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace Rts.Client.Ui
{
    /// <summary>
    /// Photographs of ships, turrets and structures for buttons and lists. Each is taken once and then shared by
    /// everything that shows it.
    /// </summary>
    internal sealed class Pictures : IDisposable
    {
        private const int Size = 192;
        // Meshes and textures that were never drawn arrive a few frames late, so a new picture is taken again
        private const int Takes = 4;
        private const int PerFrame = 3;

        private enum Subject { Unit, Turret, Structure }

        private sealed class Entry
        {
            public Model Model;
            public RenderTexture Texture;
            public Color Team;
            public int Left = Takes;
            public float Next;
        }

        private readonly HudState hud;
        private readonly PortraitStudio studio = new PortraitStudio();
        private readonly Dictionary<int, Entry> entries = new Dictionary<int, Entry>();
        private readonly List<Entry> waiting = new List<Entry>();

        public Pictures(HudState hud) { this.hud = hud; }

        /// <returns>Null when there is no model; the caller shows an icon then.</returns>
        public RenderTexture Unit(UnitType type, int owner) => Of(Subject.Unit, (int)type, 0, owner);
        public RenderTexture Turret(TurretType type, int owner) => Of(Subject.Turret, (int)type, 0, owner);
        public RenderTexture Structure(StructureType type, int level, int owner) => Of(Subject.Structure, (int)type, level, owner);

        private RenderTexture Of(Subject subject, int type, int level, int owner)
        {
            int key = (((int)subject * 64 + type) * 8 + level) * 4096 + owner;
            if (!entries.TryGetValue(key, out Entry entry))
            {
                ModelSet models = studio.Models;
                entry = new Entry { Team = hud.ColorOf(owner) };
                if (models != null)
                {
                    entry.Model = subject == Subject.Unit ? models.Unit(type, owner) : subject == Subject.Turret ? models.Turret((TurretType)type, owner) : models.Structure((StructureType)type, level);
                }
                if (entry.Model != null && entry.Model.IsUsable)
                {
                    entry.Texture = PortraitStudio.CreatePicture(Size);
                    waiting.Add(entry);
                }
                entries.Add(key, entry);
            }
            return entry.Texture;
        }

        /// <summary>Takes the pictures that were asked for, a few per frame.</summary>
        public void Refresh()
        {
            int taken = 0;
            for (int i = waiting.Count - 1; i >= 0 && taken < PerFrame; i--)
            {
                Entry entry = waiting[i];
                if (Time.unscaledTime < entry.Next) { continue; }
                studio.Take(entry.Model, entry.Team, 0f, entry.Texture);
                taken++;
                entry.Next = Time.unscaledTime + 0.2f;
                if (--entry.Left <= 0) { waiting.RemoveAt(i); }
            }
        }

        public void Dispose()
        {
            foreach (Entry entry in entries.Values)
            {
                if (entry.Texture != null) { entry.Texture.Release(); UnityEngine.Object.Destroy(entry.Texture); }
            }
            entries.Clear();
            waiting.Clear();
            studio.Dispose();
        }
    }

    /// <summary>Shows a picture, or an icon where there is none.</summary>
    internal sealed class PictureView : VisualElement
    {
        private readonly IconView icon;
        private RenderTexture shown;

        public PictureView(string classes = null, string iconClasses = null)
        {
            pickingMode = PickingMode.Ignore;
            this.AddClasses("picture").AddClasses(classes);
            icon = new IconView(Icon.None, iconClasses ?? "picture__icon");
            Add(icon);
        }

        public void Set(RenderTexture picture, Icon otherwise)
        {
            icon.Icon = picture != null ? Icon.None : otherwise;
            if (picture == shown) { return; }
            shown = picture;
            style.backgroundImage = picture != null ? new StyleBackground(Background.FromRenderTexture(picture)) : new StyleBackground(StyleKeyword.None);
        }
    }
}
