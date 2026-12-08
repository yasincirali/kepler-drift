// HUD: UI Toolkit, a single monospaced font (prototype "IBM Plex Mono"). Why monospaced: the speed changes every frame; with a
// proportional font "4.7" -> "4.1" changed width and the column jittered. Labels match the prototype (SPEED / FUEL / HEAT /
// SAMPLE) and come from the Strings table (English default, Turkish when the device is Turkish).
// Colour never carries meaning alone: when speed drops below the docking threshold it turns white AND a "DOCK" label appears;
// the shield turns amber on its last unit and the count is written too.
using System;
using UnityEngine;
using UnityEngine.UIElements;
using KeplerDrift.Core;

namespace KeplerDrift.Game
{
    public sealed class Hud : MonoBehaviour
    {
        public Font monoFont;   // TODO: IBM Plex Mono (OFL) under Assets/KeplerDrift/Fonts; when empty, Unity's built-in font
        public Action OnRetry, OnNext; public Action<bool> OnMuteChanged;
        public Action<DecodeResult, bool> OnDecode;   // GameRoot plays the matching sound + haptic (three channels)

        static readonly Color Cyan = new Color(0x7f / 255f, 0xd8 / 255f, 1f), Amber = new Color(1f, 0xb3 / 255f, 0x47 / 255f);

        UIDocument doc; VisualElement root, area, panel, endPanel; bool built;
        Label title, shield, speed, speedNote, fuel, heatLabel, sample, hint, toast, endTitle, endSub, stars;
        VisualElement heatBar, heatFill; Button retryButton, soundButton;
        int toastFrames, hintFrames; bool muted; OrbitEngine e;
        // Story (2026-12-07, docs/story.md): one typed log line as the mission opens, and on a Signal mission's docking card a
        // scrolling waveform + typed log under the stars. Typed at 40 chars/s (reading pace, motion plan 2026-12-07); a tap on the
        // card completes it at once, and the button never waits for the typing. Instant with reduced motion (typing is motion).
        const int WaveBars = 24;
        Label storyLine, storyText; VisualElement signalBox; readonly VisualElement[] bars = new VisualElement[WaveBars];
        int storyFrames; string storyFull = ""; bool storySkip;
        // Decode pad (round 4): under the waveform on a Signal card. Slots show the pattern as shapes (▮ short, ▮▮▮ long, hollow
        // = not answered yet; same glyph family as the fuel row, known to be in the font), so progress never rests on colour. Press = spring to 0.97 like other buttons; a wrong answer flashes amber.
        VisualElement decodePad; Label decodeSlots, decodeHint; SignalDecoder decoder; float padDownAt = -1, wrongAt = -9; Spring padPress;
        // Card motion (plan table, docs/sound-and-feel.md): enter 280 ms ease-out (title 0, stars 80 ms apart, button last), exit
        // 160 ms ease-in; buttons answer the finger with a spring (0.96 and back). Unscaled time: hit-stop must not stall the UI.
        VisualElement card; float cardShownAt = -1, cardExitAt = -1; bool lastPlay = true;
        Spring retryPress, soundPress; bool retryDown, soundDown; bool rm;

        void Awake()
        {
            doc = gameObject.AddComponent<UIDocument>();
            var ps = ScriptableObject.CreateInstance<PanelSettings>();
            // Logical size matches the prototype (420 x 880); on wide screens it scales by height so the bottom panel stays under the finger.
            ps.scaleMode = PanelScaleMode.ScaleWithScreenSize; ps.referenceResolution = new Vector2Int(420, 880);
            ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight; ps.match = 0.5f;
            var theme = Resources.Load<ThemeStyleSheet>("ui/theme"); if (theme != null) ps.themeStyleSheet = theme;
            doc.panelSettings = ps;
            if (monoFont == null) monoFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        public void Begin(OrbitEngine engine)
        {
            e = engine; hintFrames = 0; toastFrames = 0; storyFrames = 0; storySkip = false;
            decoder = SignalDecoder.ForSignal(); padDownAt = -1; wrongAt = -9;
            storyFull = engine.Mission.StoryBefore != null ? Strings.Get(engine.Mission.StoryBefore) : "";
            // Exit: the card leaves in 160 ms ease-in over the new mission instead of vanishing (Sync runs it).
            if (built && endPanel.style.display == DisplayStyle.Flex) { cardExitAt = Time.unscaledTime; endPanel.pickingMode = PickingMode.Ignore; }
        }

        static string Typed(string full, int frames, bool reduceMotion)
        {
            if (reduceMotion || frames < 0) return frames < 0 ? "" : full;
            int n = Mathf.Min(full.Length, (int)(frames * Timing.StoryCharsPerSecond / 60f));
            return full.Substring(0, n);
        }

        void Build()
        {
            root = doc.rootVisualElement; if (root == null) return;
            root.Clear(); root.pickingMode = PickingMode.Ignore;
            if (monoFont != null) root.style.unityFontDefinition = FontDefinition.FromFont(monoFont);
            root.style.color = Color.white;
            // Inside the safe area: absolutely positioned elements ignore the parent's padding, hence a separate inner container (SafeArea).
            area = new VisualElement(); area.pickingMode = PickingMode.Ignore; area.style.position = Position.Absolute; root.Add(area);

            title = Text(area, 12, true); title.style.position = Position.Absolute; title.style.left = 18; title.style.top = 22; title.style.letterSpacing = 2.5f;
            shield = Text(area, 12, true); shield.style.position = Position.Absolute; shield.style.right = 18; shield.style.top = 22;
            storyLine = Text(area, 11, false, "", 0.9f); storyLine.style.position = Position.Absolute; storyLine.style.left = 18; storyLine.style.right = 18;
            storyLine.style.top = 44; storyLine.style.whiteSpace = WhiteSpace.Normal; storyLine.style.color = Cyan;

            // Sound button: >= 44 pt touch target (HIG); it was 32 px in the prototype, enlarged.
            soundButton = new Button(() => { muted = !muted; OnMuteChanged?.Invoke(muted); WriteSound(); });
            soundButton.style.position = Position.Absolute; soundButton.style.right = 14; soundButton.style.bottom = 108;
            soundButton.style.width = 44; soundButton.style.height = 44; Border(soundButton, Cyan, 0.4f);
            soundButton.style.backgroundColor = new Color(0.02f, 0.05f, 0.09f, 0.6f); soundButton.style.color = Cyan; soundButton.style.fontSize = 10;
            area.Add(soundButton); WriteSound();

            panel = new VisualElement(); panel.pickingMode = PickingMode.Ignore;
            panel.style.position = Position.Absolute; panel.style.left = 14; panel.style.right = 14; panel.style.bottom = 14; panel.style.height = 78;
            panel.style.flexDirection = FlexDirection.Row; panel.style.backgroundColor = new Color(6 / 255f, 12 / 255f, 22 / 255f, 0.62f);
            Border(panel, Cyan, 0.22f); area.Add(panel);
            var c1 = Column(); Text(c1, 10, false, Strings.Get("speed"), 0.6f); speed = Text(c1, 20, true); speedNote = Text(c1, 9, false, "", 0.8f);
            var c2 = Column(); Text(c2, 10, false, Strings.Get("fuel"), 0.6f); fuel = Text(c2, 20, true);
            var c3 = Column(); heatLabel = Text(c3, 10, false, Strings.Get("heat"), 0.8f);
            heatBar = new VisualElement(); heatBar.style.height = 8; heatBar.style.marginTop = 12; Border(heatBar, Cyan, 0.6f);
            heatFill = new VisualElement(); heatFill.style.height = Length.Percent(100); heatBar.Add(heatFill); c3.Add(heatBar);
            var c4 = Column(); Text(c4, 10, false, Strings.Get("sample"), 0.6f); sample = Text(c4, 20, true);

            hint = Text(area, 12, false, Strings.Get("hint"), 0.85f);
            hint.style.position = Position.Absolute; hint.style.left = 0; hint.style.right = 0; hint.style.bottom = 120;
            hint.style.unityTextAlign = TextAnchor.MiddleCenter; hint.style.color = new Color(0xd8 / 255f, 0xf1 / 255f, 1f);
            toast = Text(area, 15, true); toast.style.position = Position.Absolute; toast.style.left = 0; toast.style.right = 0; toast.style.top = 300;
            toast.style.unityTextAlign = TextAnchor.MiddleCenter;

            endPanel = new VisualElement(); endPanel.style.position = Position.Absolute; endPanel.style.left = 0; endPanel.style.right = 0; endPanel.style.top = 0; endPanel.style.bottom = 0;
            endPanel.style.backgroundColor = new Color(3 / 255f, 5 / 255f, 10 / 255f, 0.72f); endPanel.style.justifyContent = Justify.Center; endPanel.style.alignItems = Align.Center;
            card = new VisualElement(); card.style.width = 300; card.style.paddingTop = 28; card.style.paddingBottom = 22; card.style.alignItems = Align.Center;
            card.style.backgroundColor = new Color(8 / 255f, 14 / 255f, 26 / 255f, 0.9f); Border(card, Cyan, 0.9f); endPanel.Add(card);
            endTitle = Text(card, 22, true); endTitle.style.letterSpacing = 4;
            stars = Text(card, 28, true); stars.style.marginTop = 16;
            endSub = Text(card, 10, false, "", 0.7f); endSub.style.marginTop = 6; endSub.style.whiteSpace = WhiteSpace.Normal; endSub.style.unityTextAlign = TextAnchor.MiddleCenter;
            signalBox = new VisualElement(); signalBox.style.marginTop = 14; signalBox.style.alignItems = Align.Center; signalBox.style.width = 260; card.Add(signalBox);
            var waveRow = new VisualElement(); waveRow.style.flexDirection = FlexDirection.Row; waveRow.style.alignItems = Align.Center; waveRow.style.height = 28;
            signalBox.Add(waveRow);
            for (int i = 0; i < WaveBars; i++)
            {
                var b = new VisualElement(); b.style.width = 4; b.style.marginLeft = b.style.marginRight = 2; b.style.height = 3;
                b.style.backgroundColor = Cyan; waveRow.Add(b); bars[i] = b;
            }
            storyText = Text(signalBox, 11, false, "", 1f); storyText.style.marginTop = 10; storyText.style.whiteSpace = WhiteSpace.Normal;
            storyText.style.color = Cyan; storyText.style.width = 260;
            decodePad = new VisualElement(); decodePad.style.width = 260; decodePad.style.height = 64; decodePad.style.marginTop = 12;   // >= 44 pt, wide: it is the whole input
            decodePad.style.alignItems = Align.Center; decodePad.style.justifyContent = Justify.Center; Border(decodePad, Cyan, 0.7f);
            decodeSlots = Text(decodePad, 18, true, "", 1f); decodeSlots.style.letterSpacing = 6; decodeSlots.style.color = Cyan;
            decodeHint = Text(decodePad, 9, false, Strings.Get("decode_pad"), 0.7f); decodeHint.style.marginTop = 4;
            decodePad.RegisterCallback<PointerDownEvent>(_ => { if (decoder != null && !decoder.Solved) padDownAt = Time.unscaledTime; }, TrickleDown.TrickleDown);
            decodePad.RegisterCallback<PointerUpEvent>(_ => PadUp());
            decodePad.RegisterCallback<PointerCancelEvent>(_ => padDownAt = -1);
            signalBox.Add(decodePad);
            retryButton = new Button(() => { if (e != null && e.Mode == Mode.Done) OnNext?.Invoke(); else OnRetry?.Invoke(); }) { text = Strings.Get("retry") };
            retryButton.style.width = 150; retryButton.style.height = 44; retryButton.style.marginTop = 20; retryButton.style.fontSize = 14;   // 44 pt (HIG)
            retryButton.style.backgroundColor = Color.clear; retryButton.style.color = Color.white; Border(retryButton, Cyan, 0.9f);
            card.Add(retryButton);
            Press(retryButton, d => retryDown = d); Press(soundButton, d => soundDown = d);
            card.RegisterCallback<PointerDownEvent>(_ => storySkip = true);   // tap completes the typed log
            endPanel.style.display = DisplayStyle.None; root.Add(endPanel);
            built = true;
        }

        void PadUp()
        {
            if (padDownAt < 0 || decoder == null) return;
            int frames = Mathf.RoundToInt((Time.unscaledTime - padDownAt) * 60f); padDownAt = -1;
            bool isLong = frames >= SignalDecoder.LongThreshold;
            var r = decoder.Press(frames);
            if (r == DecodeResult.Wrong) wrongAt = Time.unscaledTime;
            OnDecode?.Invoke(r, isLong);
        }

        void SyncDecode(bool reduceMotion)
        {
            string s = "";
            for (int i = 0; i < decoder.Length; i++) s += (i < decoder.Progress || decoder.Solved ? (decoder.Expects(i) ? "▮▮▮" : "▮") : (decoder.Expects(i) ? "▯▯▯" : "▯")) + (i < decoder.Length - 1 ? " " : "");
            decodeSlots.text = s;
            bool wrong = Time.unscaledTime - wrongAt < Timing.WrongWayFlash * 2;
            decodeSlots.style.color = decoder.Solved ? Color.white : wrong ? Amber : Cyan;
            decodeHint.text = decoder.Solved ? Strings.Get("decoded") : Strings.Get("decode_pad");
            Border(decodePad, decoder.Solved ? Color.white : wrong ? Amber : Cyan, 0.7f);
            if (padPress.Value == 0) padPress.Snap(1);
            padPress.Step(padDownAt >= 0 ? 0.97f : 1f, Timing.ButtonSettle, 0.7f, Time.unscaledDeltaTime);
            float k = reduceMotion ? 1 : padPress.Value; decodePad.style.scale = new Scale(new Vector3(k, k, 1));
            decodePad.style.backgroundColor = padDownAt >= 0 ? new Color(Cyan.r, Cyan.g, Cyan.b, 0.16f) : Color.clear;
        }

        VisualElement Column()
        {
            var c = new VisualElement(); c.pickingMode = PickingMode.Ignore; c.style.flexGrow = 1; c.style.flexBasis = 0;
            c.style.paddingLeft = 12; c.style.paddingTop = 10; panel.Add(c); return c;
        }

        static Label Text(VisualElement parent, int size, bool bold, string text = "", float alpha = 1)
        {
            var l = new Label(text); l.pickingMode = PickingMode.Ignore; l.style.fontSize = size;
            if (bold) l.style.unityFontStyleAndWeight = FontStyle.Bold;
            l.style.color = new Color(1, 1, 1, alpha); l.style.marginLeft = l.style.marginRight = l.style.paddingLeft = l.style.paddingRight = 0;
            parent.Add(l); return l;
        }

        static void Press(VisualElement b, System.Action<bool> set)
        {
            b.RegisterCallback<PointerDownEvent>(_ => set(true), TrickleDown.TrickleDown);
            b.RegisterCallback<PointerUpEvent>(_ => set(false)); b.RegisterCallback<PointerLeaveEvent>(_ => set(false));
            b.RegisterCallback<PointerCancelEvent>(_ => set(false));
        }

        void SyncMotion()
        {
            float dt = Time.unscaledDeltaTime;
            if (retryPress.Value == 0) retryPress.Snap(1); if (soundPress.Value == 0) soundPress.Snap(1);   // first frame
            retryPress.Step(retryDown ? 0.96f : 1f, Timing.ButtonSettle, 0.7f, dt);
            soundPress.Step(soundDown ? 0.96f : 1f, Timing.ButtonSettle, 0.7f, dt);
            float rs = rm ? 1 : retryPress.Value, ss = rm ? 1 : soundPress.Value;
            retryButton.style.scale = new Scale(new Vector3(rs, rs, 1)); soundButton.style.scale = new Scale(new Vector3(ss, ss, 1));
            // Reduced motion: the press still shows, as a brightness change instead of a scale.
            retryButton.style.backgroundColor = rm && retryDown ? new Color(Cyan.r, Cyan.g, Cyan.b, 0.25f) : Color.clear;
        }

        static void Border(VisualElement el, Color c, float alpha)
        {
            var r = new Color(c.r, c.g, c.b, alpha);
            el.style.borderTopWidth = el.style.borderBottomWidth = el.style.borderLeftWidth = el.style.borderRightWidth = 1;
            el.style.borderTopColor = el.style.borderBottomColor = el.style.borderLeftColor = el.style.borderRightColor = r;
        }

        void WriteSound() { if (soundButton != null) soundButton.text = Strings.Get(muted ? "sound_off" : "sound"); }

        public void OnEvent(EventRecord ev)
        {
            if (!built) return;
            string t = null; Color c = Cyan;
            switch (ev.Kind)
            {
                case GameEvent.Perfect: t = ev.Value > 1 ? Strings.Get("perfect") + " ×" + ev.Value : Strings.Get("perfect"); break;
                case GameEvent.Sample: t = Strings.Get("sample") + " " + ev.Value + "/3"; break;
                case GameEvent.HeatBurn: t = Strings.Get("heat"); c = Amber; break;
                case GameEvent.Hit: t = Strings.Get("hit"); c = Amber; break;
                case GameEvent.TooFast: t = Strings.Get("too_fast"); c = Amber; break;
                case GameEvent.Dock: t = Strings.Get("soft_landing"); c = Color.white; break;
                case GameEvent.RelayLit: t = Strings.Get("relay_lit") + " " + ev.Value; break;
                case GameEvent.GateOpen: t = Strings.Get("gate_open"); c = Color.white; break;
                case GameEvent.GateBlocked: t = Strings.Get("gate_closed"); c = Amber; break;
                case GameEvent.WrongWay: t = Strings.Get("wrong_way"); c = Amber; break;
                // Round 4: rewards in white/gold family, words carry the meaning (never colour alone).
                case GameEvent.Slingshot: t = Strings.Get("slingshot"); c = Color.white; break;
                case GameEvent.StageArmed: t = Strings.Get("stage_armed"); break;
                case GameEvent.StageFire: t = Strings.Get("stage_fire"); c = Color.white; break;
                case GameEvent.Shatter: t = Strings.Get("shatter"); c = Color.white; break;
                case GameEvent.ShieldUp: t = Strings.Get("shield_up"); c = Color.white; break;
            }
            if (t == null) return;
            toast.text = t; toast.style.color = c; toastFrames = 70;
        }

        public void Sync(OrbitEngine engine, bool reduceMotion, int signalFrame = -1)
        {
            e = engine;
            if (!built) { Build(); if (!built) return; }
            SafeArea(); rm = reduceMotion; SyncMotion();
            title.text = Strings.Get("mission." + e.Mission.Id, e.Mission.Name);
            string k = ""; for (int i = 0; i < Mission.ShieldMax; i++) k += i < e.Shield ? "■" : "□";
            shield.text = Strings.Get("shield") + " " + k; shield.style.color = e.Shield == 1 ? Amber : Cyan;
            double sp = e.Probe.Speed; bool safe = sp < Station.SafeSpeed;
            // Below the docking threshold: white + "DOCK" note, the "you can come in now" signal (not colour alone).
            speed.text = sp.ToString("0.0", Strings.Culture); speed.style.color = safe ? Color.white : Cyan; speedNote.text = safe ? Strings.Get("landing") : "";
            string f = ""; for (int i = 0; i < Mission.FuelMax; i++) f += i < e.Fuel ? "▮" : "▯";
            // A loaded kick stage shows as a "+" after the fuel cells: the next tap is free and bigger (shape, not colour only).
            if (e.StageArmed) f += " +";
            fuel.text = f; fuel.style.color = e.Fuel <= 0 && !e.StageArmed ? Amber : Cyan;
            bool hot = e.Heat > 60; var hc = hot ? Amber : Cyan;
            heatLabel.style.visibility = heatBar.style.visibility = e.Heat > 0 ? Visibility.Visible : Visibility.Hidden;
            heatLabel.text = Strings.Get("heat") + " " + Math.Round(e.Heat) + "%"; heatLabel.style.color = hc;
            heatFill.style.width = Length.Percent((float)e.Heat); heatFill.style.backgroundColor = hc;
            sample.text = e.SamplesTaken + "/3"; sample.style.color = e.SamplesTaken >= 3 ? Color.white : Cyan;
            // Hint for the first 3 seconds (180 frames), fading out over the last half second.
            hintFrames++; hint.style.opacity = e.Mode != Mode.Play ? 0 : hintFrames < 150 ? 0.85f : Mathf.Max(0, 0.85f * (180 - hintFrames) / 30f);
            if (toastFrames > 0) toastFrames--; toast.style.opacity = Mathf.Clamp01(toastFrames / 20f);
            // Opening log line: typed, held ~5 s, faded over 0.5 s; never blocks input (pickingMode Ignore).
            storyFrames++;
            storyLine.text = Typed(storyFull, storyFrames - 20, reduceMotion);
            storyLine.style.opacity = e.Mode != Mode.Play ? 0 : storyFrames < 320 ? 0.9f : Mathf.Max(0, 0.9f * (350 - storyFrames) / 30f);
            // TODO(pop): 9-frame grow when a HUD number changes (none with reduced motion); TODO(edge arrow): when the target is off-frame.
            float now = Time.unscaledTime;
            if (e.Mode == Mode.Play)
            {
                lastPlay = true; cardShownAt = -1;
                if (cardExitAt >= 0)
                {
                    float x = (now - cardExitAt) / Timing.CardOut;
                    if (x >= 1) { cardExitAt = -1; endPanel.style.display = DisplayStyle.None; }
                    else { endPanel.style.opacity = 1 - Ease.InCubic(x); if (!reduceMotion) card.style.translate = new Translate(0, 8 * Ease.InCubic(x)); }
                }
                else endPanel.style.display = DisplayStyle.None;
                return;
            }
            if (lastPlay) { lastPlay = false; cardShownAt = now; cardExitAt = -1; endPanel.pickingMode = PickingMode.Position; }
            endPanel.style.display = DisplayStyle.Flex;
            float since = now - cardShownAt, ein = Ease.OutCubic(since / Timing.CardIn);
            endPanel.style.opacity = ein;
            card.style.translate = new Translate(0, reduceMotion ? 0 : 12 * (1 - ein));
            float buttonAt = e.Mode == Mode.Done && e.Mission.Signal ? Timing.StoryButtonAt : Timing.CardButtonAt;
            float bin = Ease.OutCubic((since - buttonAt) / 0.12f);
            retryButton.style.opacity = bin; retryButton.pickingMode = bin > 0.5f ? PickingMode.Position : PickingMode.Ignore;
            if (e.Mode == Mode.Done)
            {
                var st = e.Stars(); string s = "";
                // Stars arrive one by one, 80 ms apart after the title; a not-yet-shown star keeps its width (alpha 0) so the row
                // does not shift.
                for (int i = 0; i < 3; i++)
                {
                    string g = st[i] ? "★" : "☆";
                    s += (since >= Timing.CardStarStagger * (i + 1) ? g : "<alpha=#00>" + g + "</alpha>") + (i < 2 ? "  " : "");
                }
                endTitle.text = Strings.Get("mission_complete"); endTitle.style.color = Color.white; stars.text = s;
                retryButton.text = Strings.Get("next_mission");
                bool sig = e.Mission.Signal;
                signalBox.style.display = sig ? DisplayStyle.Flex : DisplayStyle.None;
                if (sig) SyncSignal(signalFrame, reduceMotion);
                // What each star was for is written too (not colour/shape alone).
                endSub.text = Strings.Get("star_dock") + " " + (st[0] ? "✓" : "–") + "   " + Strings.Get("star_samples") + " " + (st[1] ? "✓" : "–") + "   " + Strings.Get("star_fuel") + " " + (st[2] ? "✓" : "–");
                // TODO(star ping): a sound + haptic tick on each earned star as it appears (three channels).
            }
            else { endTitle.text = Strings.Get("signal_lost"); endTitle.style.color = Amber; stars.text = "— — —"; endSub.text = ""; retryButton.text = Strings.Get("retry"); signalBox.style.display = DisplayStyle.None; }
        }

        // Waveform: bar i shows the pattern 3 frames earlier than bar i+1, so the pulses scroll left like a scope trace; the newest
        // sample is on the right. Reduced motion: no scroll, every bar shows the current state (a flash, not movement).
        // The pulse is also written in text ("3 short, 1 long" in the log), so the meaning never rests on the picture alone.
        void SyncSignal(int sf, bool reduceMotion)
        {
            for (int i = 0; i < WaveBars; i++)
            {
                int f = reduceMotion ? sf : sf - (WaveBars - 1 - i) * 3;
                int p = SignalPattern.Active(f);
                float h = p < 0 ? 3 + ((i * 7 + sf) % 3) : SignalPattern.IsLong(p) ? 26 : 18;
                bars[i].style.height = sf < 0 ? 3 : h;
                bars[i].style.opacity = p < 0 ? 0.35f : 1f;
            }
            string story = e.Mission.StoryAfter != null ? Strings.Get(e.Mission.StoryAfter) : "";
            storyText.text = Typed(story, sf, reduceMotion || storySkip) + (decoder != null && decoder.Solved ? "\n" + Strings.Get("story." + e.Mission.Id + ".decoded") : "");
            if (decoder != null) SyncDecode(reduceMotion);
        }

        // Safe area: the notch and home indicator must not cut into the HUD.
        void SafeArea()
        {
            var sa = Screen.safeArea; if (Screen.height <= 0) return;
            float scale = 880f / Screen.height;   // approximate: panel scale; ±10% with MatchWidthOrHeight 0.5
            area.style.top = (Screen.height - sa.yMax) * scale; area.style.bottom = sa.yMin * scale;
            area.style.left = sa.xMin * scale; area.style.right = (Screen.width - sa.xMax) * scale;
        }

        // Screen px (Input System: bottom-left origin) -> panel; UI Toolkit expects a top-left origin.
        public bool OverButton(Vector2 screen)
        {
            if (!built || root.panel == null) return false;
            var p = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(screen.x, Screen.height - screen.y));
            for (var el = root.panel.Pick(p); el != null; el = el.parent) if (el is Button) return true;
            return false;
        }
    }
}
