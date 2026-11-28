using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace IslandGame
{
    // Tutorial skip (maintenance/tutorial-skip-20261125): a "건너뛰기" button in the top-right slots of the lobby and menu
    // buttons, which the tutorial hides (TutorialHudFilter.HideSceneExits), and one confirm before skipping.
    // Skipping counts as completion: TutorialStageEntry.Leave(true) (flag + Island). Steps: TutorialFlowRules.NextSkipStep.
    // The button lives in the battle HUD's top group (it follows the Safe Area like the buttons it replaces); the HUD class
    // itself is not changed. Labels are Hangul and spaces only: device fonts do not draw symbol glyphs.
    [DisallowMultipleComponent]
    [RequireComponent(typeof(TutorialStageEntry))]
    public sealed class TutorialSkipControl : MonoBehaviour
    {
        public const string SkipLabel = "건너뛰기";
        public const string ContinueLabel = "계속";
        public const string ConfirmTitle = "튜토리얼을 건너뛸까요";
        public const string ConfirmInfo = "건너뛰면 다음 실행부터 나오지 않습니다";
        public const string ButtonName = "TutorialSkip";
        public const string DialogName = "TutorialSkipConfirm";

        // HUD canvas paths (IslandBattleHud.Initialize) and the lobby + menu slots in manifest units (1080x2340, top-left).
        const string CanvasPath = "RpgBattleCanvas";
        const string TopPath = "RpgBattleCanvas/Hud/Top";
        static readonly Rect ButtonRect = new Rect(780, 70, 264, 108);
        static readonly Vector2 PanelSize = new Vector2(860, 480);
        static readonly Color Body = new Color(.055f, .085f, .115f, .92f);
        static readonly Color Rim = new Color(.79f, .65f, .38f);
        static readonly Color Ink = new Color(.95f, .91f, .78f);
        static readonly Color Shade = new Color(0, 0, 0, .6f);

        TutorialStageEntry entry;
        IslandApp app;
        IslandHudStick stick;
        TMP_FontAsset font;
        GameObject button;
        GameObject dialog;
        TutorialFlowRules.SkipStep step;

        public TutorialFlowRules.SkipStep Step => step;
        public bool ButtonVisible => button && button.activeInHierarchy;
        public bool ConfirmVisible => dialog && dialog.activeInHierarchy;

        public static TutorialSkipControl Ensure(TutorialStageEntry owner)
        {
            var control = owner.GetComponent<TutorialSkipControl>();
            return control ? control : owner.gameObject.AddComponent<TutorialSkipControl>();
        }

        // Builds the button and the (hidden) confirm on the client's battle HUD. Called once by TutorialStageEntry.Start.
        public void Show(IslandApp client)
        {
            entry = GetComponent<TutorialStageEntry>();
            app = client;
            var hud = client ? client.GetComponent<IslandBattleHud>() : null;
            var top = hud ? hud.transform.Find(TopPath) as RectTransform : null;
            var canvas = hud ? hud.transform.Find(CanvasPath) as RectTransform : null;
            if (!top || !canvas || button)
            {
                if (!button)
                {
                    Debug.LogError("TutorialSkipControl: no battle HUD to put the skip button on.");
                }

                return;
            }

            font = hud.RuntimeFont;
            stick = hud.GetComponentInChildren<IslandHudStick>(true);
            var skip = NewButton(top, ButtonName, SkipLabel, 40, Press);
            Box(skip, ButtonRect.x, ButtonRect.y, ButtonRect.width, ButtonRect.height);
            button = skip.gameObject;
            dialog = BuildDialog(canvas);
            dialog.SetActive(false);
        }

        public void Press()
        {
            Apply(TutorialFlowRules.SkipInput.Press);
        }

        public void Confirm()
        {
            Apply(TutorialFlowRules.SkipInput.Confirm);
        }

        public void Cancel()
        {
            Apply(TutorialFlowRules.SkipInput.Cancel);
        }

        void Apply(TutorialFlowRules.SkipInput input)
        {
            var next = TutorialFlowRules.NextSkipStep(step, input, entry && entry.Leaving);
            if (next == step)
            {
                return;
            }

            step = next;
            var audio = app ? app.GetComponent<RpgAudio>() : null;
            if (audio)
            {
                audio.Click();
            }

            if (stick)
            {
                stick.ResetInput();
            }

            if (dialog)
            {
                dialog.SetActive(step == TutorialFlowRules.SkipStep.Confirming);
            }

            if (step == TutorialFlowRules.SkipStep.Leaving && entry)
            {
                entry.Leave(true);
            }
        }

        // Full-screen shade over the whole HUD (it only blocks touches), a centred panel, the question and the two buttons.
        GameObject BuildDialog(RectTransform canvas)
        {
            var shade = NewRect(DialogName, canvas);
            shade.anchorMin = Vector2.zero;
            shade.anchorMax = Vector2.one;
            shade.offsetMin = shade.offsetMax = Vector2.zero;
            var shadeImage = shade.gameObject.AddComponent<Image>();
            shadeImage.color = Shade;
            shadeImage.raycastTarget = true;

            var panel = NewRect("Panel", shade);
            panel.anchorMin = panel.anchorMax = panel.pivot = Vector2.one * .5f;
            panel.sizeDelta = PanelSize;
            Plate(panel);
            var title = NewLabel(panel, "Title", ConfirmTitle, 52);
            title.fontStyle = FontStyles.Bold;
            Box((RectTransform)title.transform, 30, 56, PanelSize.x - 60, 80);
            var info = NewLabel(panel, "Info", ConfirmInfo, 32);
            Box((RectTransform)info.transform, 30, 156, PanelSize.x - 60, 60);
            var skip = NewButton(panel, "Skip", SkipLabel, 40, Confirm);
            Box(skip, 60, 300, 350, 124);
            var keep = NewButton(panel, "Continue", ContinueLabel, 40, Cancel);
            Box(keep, PanelSize.x - 410, 300, 350, 124);
            return shade.gameObject;
        }

        RectTransform NewButton(RectTransform parent, string name, string text, float size, UnityEngine.Events.UnityAction action)
        {
            var r = NewRect(name, parent);
            var art = Plate(r);
            art.raycastTarget = true;
            var b = r.gameObject.AddComponent<Button>();
            b.targetGraphic = art;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.onClick.AddListener(action);
            var label = NewLabel(r, name + "Text", text, size);
            var l = (RectTransform)label.transform;
            l.anchorMin = Vector2.zero;
            l.anchorMax = Vector2.one;
            l.offsetMin = l.offsetMax = Vector2.zero;
            return r;
        }

        static IslandHudArt Plate(RectTransform r)
        {
            var art = r.gameObject.AddComponent<IslandHudArt>();
            art.shape = IslandHudArt.Kind.Plate;
            art.liquid = Body;
            art.edge = Rim;
            art.raycastTarget = false;
            return art;
        }

        TextMeshProUGUI NewLabel(RectTransform parent, string name, string text, float size)
        {
            var t = NewRect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
            if (font)
            {
                t.font = font;
            }

            t.text = text;
            t.fontSize = size;
            t.color = Ink;
            t.alignment = TextAlignmentOptions.Center;
            t.raycastTarget = false;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            return t;
        }

        static RectTransform NewRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        // Top-left box in the parent's units (the HUD's Box helper).
        static void Box(RectTransform r, float x, float y, float w, float h)
        {
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1);
            r.anchoredPosition = new Vector2(x, -y);
            r.sizeDelta = new Vector2(w, h);
        }

        void OnDestroy()
        {
            if (button)
            {
                Destroy(button);
            }

            if (dialog)
            {
                Destroy(dialog);
            }
        }
    }
}
