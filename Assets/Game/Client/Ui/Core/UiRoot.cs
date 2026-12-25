using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Rts.Client.Ui
{
    /// <summary>How large the interface is drawn for a given screen.</summary>
    internal static class UiScale
    {
        // Every screen is laid out to fit this many units, so a larger interface can never push things off screen
        public const float MinWidth = 1440f, MinHeight = 810f;

        /// <summary>
        /// Size of the layout for a screen. 1920 x 1080 maps one to one. Smaller screens get a relatively larger
        /// interface, because text at two thirds of its size is hard to read.
        /// </summary>
        public static Vector2 LayoutSize(float width, float height, float userScale)
        {
            if (width < 1f || height < 1f) { return new Vector2(1920f, 1080f); }
            float layoutHeight = Mathf.Clamp(960f + (height - 720f) / 360f * 120f, 900f, 1080f);
            float scale = Mathf.Min(height / layoutHeight, width / (layoutHeight * 16f / 9f));
            scale *= Mathf.Clamp(userScale, 0.5f, 2f);
            scale = Mathf.Min(scale, width / MinWidth, height / MinHeight);
            return new Vector2(width / scale, height / scale);
        }
    }

    /// <summary>One interface layer: its document, its panel settings, its tooltips and its pointer test.</summary>
    internal sealed class UiRoot
    {
        private const string Folder = "Ui/";

        /// <summary>Set before a screen is shown to draw it into a texture, for previews and tests.</summary>
        internal static RenderTexture PreviewTarget;

        private readonly PanelSettings settings;
        private int width, height;
        private float userScale;
        private int pickedFrame = -1;
        private bool picked;

        public UIDocument Document { get; }
        public VisualElement Root { get; }
        public TooltipLayer Tooltips { get; }

        public UiRoot(GameObject host, int order)
        {
            var template = Resources.Load<PanelSettings>(Folder + "Panel");
            settings = UnityEngine.Object.Instantiate(template);
            settings.name = host.name + " panel";
            settings.sortingOrder = order;
            settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            settings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            settings.match = 1f;
            Rescale();

            var holder = new GameObject("Interface document");
            holder.transform.SetParent(host.transform, false);
            holder.SetActive(false);
            Document = holder.AddComponent<UIDocument>();
            Document.panelSettings = settings;
            holder.SetActive(true);

            Root = Document.rootVisualElement;
            Root.AddToClassList("ui");
            Root.pickingMode = PickingMode.Ignore;
            Root.style.flexGrow = 1f;
            Tooltips = new TooltipLayer(Root);

            // Space, Enter, Tab and the arrows belong to the game, not to focus navigation
            Root.RegisterCallback<NavigationMoveEvent>(Swallow, TrickleDown.TrickleDown);
            Root.RegisterCallback<NavigationSubmitEvent>(Swallow, TrickleDown.TrickleDown);
        }

        private static void Swallow(EventBase e)
        {
            if (e.target is VisualElement v && v.FirstOfType<TextField>() != null && e is NavigationSubmitEvent) { return; }
            e.StopPropagation();
            (e.target as VisualElement)?.focusController?.IgnoreEvent(e);
        }

        /// <summary>Call every frame; does nothing until the screen or the setting changes.</summary>
        public void Rescale()
        {
            RenderTexture target = PreviewTarget;
            if (settings.targetTexture != target) { settings.targetTexture = target; }
            int w = target != null ? target.width : Screen.width, h = target != null ? target.height : Screen.height;
            float user = GameSettings.InterfaceScale;
            if (w == width && h == height && user == userScale) { return; }
            width = w;
            height = h;
            userScale = user;
            Vector2 size = UiScale.LayoutSize(w, h, user);
            settings.referenceResolution = new Vector2Int(Mathf.RoundToInt(size.x), Mathf.RoundToInt(size.y));
        }

        /// <summary>True when the pointer is on something the player can see and use. Computed once per frame at most.</summary>
        public bool PointerOver()
        {
            if (pickedFrame == Time.frameCount) { return picked; }
            pickedFrame = Time.frameCount;
            IPanel panel = Root.panel;
            Mouse mouse = Mouse.current;
            if (panel == null || mouse == null) { return picked = false; }
            // While something is being dragged the pointer belongs to it, wherever it goes
            if (panel.GetCapturingElement(PointerId.mousePointerId) != null) { return picked = true; }
            Vector2 screen = mouse.position.ReadValue();
            return picked = PointAt(screen) != null;
        }

        internal VisualElement PointAt(Vector2 screen)
        {
            IPanel panel = Root.panel;
            if (panel == null || width < 1 || height < 1) { return null; }
            // The panel always fills the screen. Input counts from the bottom, the panel from the top.
            Rect all = panel.visualTree.layout;
            return panel.Pick(new Vector2(screen.x / width * all.width, (1f - screen.y / height) * all.height));
        }

        public void Destroy()
        {
            Tooltips.Dispose();
            if (Document != null) { UnityEngine.Object.Destroy(Document.gameObject); }
            UnityEngine.Object.Destroy(settings);
        }
    }
}
