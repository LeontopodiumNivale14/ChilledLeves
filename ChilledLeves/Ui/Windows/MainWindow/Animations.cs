using ChilledLeves.Enums;
using Dalamud.Interface.Colors;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using System.Collections.Generic;

namespace ChilledLeves.Ui.Windows.MainWindow
{
    internal partial class Window_Main
    {
        public enum TabTransitionStyle
        {
            None,
            Fade,
            FadeSlideX,
            FadeSlideY,
        }
        public static TabTransitionStyle TransitionStyle = TabTransitionStyle.FadeSlideX;

        // ---- Tuning knobs ----
        private const float IndicatorSpeed = 16f;     // higher = snappier
        private const float TransitionDuration = 0.18f; // seconds
        private const float TransitionSlidePx = 14f;  // scaled by GlobalScale

        #region Sliding sidebar indicator

        // Set while the indicator is painting the selection, so tabs skip their own selected paint
        private static bool _indicatorOwnsSelection;

        // Published each frame so icons can color themselves by how much the indicator covers them
        private static Vector2 _indScreenMin;
        private static Vector2 _indScreenMax;
        private static float _indScreenAlpha;

        private readonly Dictionary<WindowSelection, (Vector2 Min, Vector2 Max)> _tabRects = new();
        private bool _indInit;
        private float _indAlpha;
        private Vector2 _indMin;
        private Vector2 _indMax;

        private void RecordTabRect(WindowSelection tab, Vector2 origin, bool fullWidth, float width, float padY)
        {
            var min = ImGui.GetItemRectMin() - origin;
            var max = ImGui.GetItemRectMax() - origin;

            min.Y -= padY;
            max.Y += padY;

            if (fullWidth)
            {
                min.X = 0f;
                max.X = width;
            }

            _tabRects[tab] = (min, max);
        }

        private static Vector4 WithAlpha(Vector4 c, float a) => new(c.X, c.Y, c.Z, c.W * a);

        private void UpdateAndDrawIndicator(Vector2 origin, bool compact)
        {
            _indicatorOwnsSelection = false;

            if (!C.Animations_Enabled)
            {
                // Tabs paint their own selection. Reset so re-enabling snaps into place
                // instead of sweeping in from wherever the indicator was left.
                _indInit = false;
                return;
            }

            float k = 1f - MathF.Exp(-IndicatorSpeed * ImGui.GetIO().DeltaTime);
            bool hasTarget = _tabRects.TryGetValue(C.SelectedTab, out var target);

            _indAlpha += ((hasTarget ? 1f : 0f) - _indAlpha) * k;

            if (hasTarget)
            {
                // First use, or coming back from Settings (faded out): appear in place instead of flying across
                if (!_indInit || _indAlpha < 0.05f)
                {
                    _indMin = target.Min;
                    _indMax = target.Max;

                    if (!_indInit)
                    {
                        _indAlpha = 1f;
                        _indInit = true;
                    }
                }
                else
                {
                    _indMin = Vector2.Lerp(_indMin, target.Min, k);
                    _indMax = Vector2.Lerp(_indMax, target.Max, k);
                }
            }

            // Tabs only hand off their selected paint while a tab in this list is selected
            _indicatorOwnsSelection = hasTarget;

            var min = origin + _indMin;
            var max = origin + _indMax;

            _indScreenMin = min;
            _indScreenMax = max;
            _indScreenAlpha = _indAlpha;

            if (_indAlpha < 0.01f)
                return;

            var scale = ImGuiHelpers.GlobalScale;
            var drawList = ImGui.GetWindowDrawList();
            var rounding = ImGui.GetStyle().FrameRounding;
            bool ice = C.UseIceTheme;

            if (compact)
            {
                Vector4 fill = ice ? Theme_Colors.DeepIceBlue : ImGui.GetStyle().Colors[(int)ImGuiCol.Button];
                Vector4 accent = ice ? Theme_Colors.IceBlue : ImGuiColors.ParsedGold;

                drawList.AddRectFilled(min, max, ImGui.GetColorU32(WithAlpha(fill, _indAlpha)), rounding);
                drawList.AddRect(min, max, ImGui.GetColorU32(WithAlpha(accent, _indAlpha)), rounding, ImDrawFlags.None, 1.5f);
                return;
            }

            Vector4 rowFill = ImGui.GetStyle().Colors[(int)ImGuiCol.HeaderActive];
            Vector4 bar = ice ? Theme_Colors.SidebarAccent : ImGuiColors.ParsedGold;

            drawList.AddRectFilled(min, max, ImGui.GetColorU32(WithAlpha(rowFill, _indAlpha)), rounding);
            drawList.AddRectFilled(min, new Vector2(min.X + 4f * scale, max.Y), ImGui.GetColorU32(WithAlpha(bar, _indAlpha)));
        }

        #endregion

        #region Tab content transition

        private WindowSelection? _shownTab;
        private double _transitionStart;

        private static float EaseOutCubic(float t)
        {
            float inv = 1f - t;
            return 1f - inv * inv * inv;
        }

        // Returns 0..1 eased progress; 1 means "done, draw normally"
        private float GetTransitionProgress(WindowSelection selectedTab)
        {
            // First frame: nothing to animate from
            if (_shownTab == null)
            {
                _shownTab = selectedTab;
                return 1f;
            }

            // Keep tracking even while disabled so re-enabling doesn't replay an old switch
            if (_shownTab != selectedTab)
            {
                _shownTab = selectedTab;
                _transitionStart = ImGui.GetTime();
            }

            if (!C.Animations_Enabled)
                return 1f;

            float t = (float)((ImGui.GetTime() - _transitionStart) / TransitionDuration);
            if (t >= 1f)
                return 1f;

            return EaseOutCubic(MathF.Max(0f, t));
        }

        // Fades (and optionally slides) the details pane. Returns null when there's nothing to undo.
        private IDisposable? PushTabTransition(WindowSelection selectedTab)
        {
            float progress = GetTransitionProgress(selectedTab);
            if (progress >= 1f)
                return null;

            if (C.Animations_Slide)
            {
                float slide = (1f - progress) * TransitionSlidePx * ImGuiHelpers.GlobalScale;
                ImGui.SetCursorPosX(ImGui.GetCursorPosX() + slide);
            }

            return ImRaii.PushStyle(ImGuiStyleVar.Alpha, progress);
        }

        #endregion
    }
}
