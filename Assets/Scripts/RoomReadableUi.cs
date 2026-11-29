using UnityEngine;
using UnityEngine.UI;

public static class RoomReadableUi
{
    public static Font Font { get; private set; }
    private static Sprite buttonPaper;
    public static readonly Color Ink = new Color(.16f, .115f, .085f);
    public static float HintAlpha => .12f+.88f*(.5f+.5f*Mathf.Sin(Time.unscaledTime*3.2f));
    public static float Scale => Mathf.Clamp(Screen.height / 900f, .9f, 1.7f);

    public static GUIStyle PaperLabel(int size, FontStyle weight = FontStyle.Normal)
    {
        var style = new GUIStyle(GUI.skin.label) { fontSize = size, fontStyle = weight, font = Font };
        SetTextColor(style, Ink);
        return style;
    }

    public static void SetTextColor(GUIStyle style, Color color)
    {
        foreach (GUIStyleState state in new[] { style.normal, style.hover, style.active, style.focused,
            style.onNormal, style.onHover, style.onActive, style.onFocused })
            state.textColor = color;
    }

    public static Rect BackRect => BookmarkNavigation.Area;
    public static bool BackButton()
    {
        return BookmarkNavigation.ConsumeClick();
    }

    private static Texture2D hintDisc;
    public static void HintLight(Rect rect)
    {
        if(hintDisc==null)hintDisc=Resources.Load<Texture2D>("Demo/UI/map-light");
        if(hintDisc==null)return;
        var old=GUI.color;GUI.color=new Color(1,1,1,.08f+.75f*Mathf.Pow(HintAlpha,2));GUI.DrawTexture(rect,hintDisc);GUI.color=old;
    }

    public static bool PaperButton(Rect rect, string text, float fontScale = -1f)
    {
        if(text=="К разговору"||text=="К архиву"||text=="К доске"||text=="Назад в комнату")return BackButton();
        return GameUiArt.LabelButton("empty_button",rect,text);
    }

    public static void DrawPaper(Sprite sprite, Rect rect)
    {
        if (sprite == null) return;
        Rect source = sprite.rect;
        Texture2D texture = sprite.texture;
        GUI.DrawTextureWithTexCoords(rect, texture, new Rect(source.x / texture.width, source.y / texture.height,
            source.width / texture.width, source.height / texture.height));
    }

    public static void Configure(DialogueRunner runner)
    {
        Font = runner.dialogueText != null ? runner.dialogueText.font : null;
        buttonPaper = runner.choiceButtonPrefab != null ? runner.choiceButtonPrefab.GetComponent<Image>().sprite : null;
        Canvas canvas = runner.GetComponentInParent<Canvas>();
        if (canvas == null) return;
        CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
        if (scaler == null) scaler = canvas.gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = .8f;
        var dialogueCanvas=runner.GetComponent<Canvas>();
        if(dialogueCanvas==null)dialogueCanvas=runner.gameObject.AddComponent<Canvas>();
        dialogueCanvas.overrideSorting=true;dialogueCanvas.sortingOrder=5000;
        if(runner.GetComponent<GraphicRaycaster>()==null)runner.gameObject.AddComponent<GraphicRaycaster>();
        RectTransform panel = runner.GetComponent<RectTransform>();
        panel.anchorMin = panel.anchorMax = new Vector2(.5f, 0);
        panel.pivot = new Vector2(.5f, 0);
        panel.anchoredPosition = new Vector2(0, 24);
        panel.sizeDelta = new Vector2(1120, 180);
        panel.localScale = Vector3.one;
        if (runner.nameText != null)
        {
            Layout(runner.nameText.rectTransform, new Vector2(.075f, .755f), new Vector2(.33f, .925f));
            runner.nameText.fontSize = 22;
            runner.nameText.resizeTextForBestFit = true;
            runner.nameText.resizeTextMinSize = 18; runner.nameText.resizeTextMaxSize = 22;
            runner.nameText.alignment = TextAnchor.MiddleLeft;
            runner.nameText.horizontalOverflow = HorizontalWrapMode.Wrap;
            runner.nameText.color = Ink;
            runner.nameText.raycastTarget = false;
        }
        if (runner.dialogueText != null)
        {
            Layout(runner.dialogueText.rectTransform, new Vector2(.055f, .19f), new Vector2(.945f, .66f));
            runner.dialogueText.fontSize = 24;
            runner.dialogueText.resizeTextForBestFit = true;
            runner.dialogueText.resizeTextMinSize = 21; runner.dialogueText.resizeTextMaxSize = 24;
            runner.dialogueText.horizontalOverflow = HorizontalWrapMode.Wrap;
            runner.dialogueText.verticalOverflow = VerticalWrapMode.Truncate;
            runner.dialogueText.alignment = TextAnchor.UpperLeft;
            runner.dialogueText.lineSpacing = 1.08f;
            runner.dialogueText.color = Ink;
            runner.dialogueText.raycastTarget = false;
        }
        if (runner.choicesContainer != null)
        {
            var rect = (RectTransform)runner.choicesContainer;
            rect.anchorMin = new Vector2(0, 1);
            rect.anchorMax = new Vector2(1, 1);
            rect.pivot = new Vector2(.5f, 0);
            rect.anchoredPosition = new Vector2(0, 12);
            rect.sizeDelta = Vector2.zero;
            rect.localScale = Vector3.one;
            var background = rect.GetComponent<Image>();
            if (background != null) background.enabled = false;
            var sceneLayout = rect.GetComponent<LayoutGroup>();
            if (sceneLayout != null) sceneLayout.enabled = false;
        }
    }

    public static void FitContent(DialogueRunner runner)
    {
        RectTransform panel = runner.GetComponent<RectTransform>();
        RectTransform canvas = runner.GetComponentInParent<Canvas>().rootCanvas.GetComponent<RectTransform>();
        Canvas.ForceUpdateCanvases();
        panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, Mathf.Min(1120, canvas.rect.width - 64));
        if (runner.dialogueText != null) runner.dialogueText.resizeTextForBestFit = false;
        Canvas.ForceUpdateCanvases();
        float needed = runner.dialogueText != null ? (runner.dialogueText.preferredHeight + 12) / .47f : 180;
        panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, Mathf.Clamp(needed, 180, canvas.rect.height * .3f));
        if (runner.dialogueText != null) runner.dialogueText.resizeTextForBestFit = true;
        if (runner.choicesContainer == null) return;
        FitReplyRow((RectTransform)runner.choicesContainer, panel.rect.width);
    }

    private static void FitReplyRow(RectTransform replies, float panelWidth)
    {
        const float gap = 10f;
        int count = 0;
        foreach (Transform child in replies)
            if (child.gameObject.activeSelf) count++;
        if (count == 0) return;

        float width = (panelWidth - (count - 1) * gap) / count;
        float padding = Mathf.Clamp(width * .09f, 12f, 28f);
        float height = 70f;
        int index = 0;
        foreach (RectTransform button in replies)
        {
            if (!button.gameObject.activeSelf) continue;
            button.anchorMin = new Vector2(index / (float)count, 0);
            button.anchorMax = new Vector2(++index / (float)count, 1);
            float before = gap * (index - 1) / count;
            float after = gap * (count - index) / count;
            button.offsetMin = new Vector2(before, 0);
            button.offsetMax = new Vector2(-after, 0);
            button.localScale = Vector3.one;

            var label = button.GetComponentInChildren<Text>();
            if (label == null) continue;
            label.rectTransform.offsetMin = new Vector2(padding, 14);
            label.rectTransform.offsetMax = new Vector2(-padding, -14);
            var settings = label.GetGenerationSettings(new Vector2(width - 2 * padding, 0));
            settings.fontSize = label.resizeTextMaxSize;
            settings.resizeTextForBestFit = false;
            float textHeight = label.cachedTextGeneratorForLayout.GetPreferredHeight(label.text, settings) / label.pixelsPerUnit;
            height = Mathf.Max(height, textHeight + 28);
        }
        replies.sizeDelta = new Vector2(0, height);
    }

    private static void Layout(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = min; rect.anchorMax = max; rect.offsetMin = rect.offsetMax = Vector2.zero;
        rect.localScale = Vector3.one;
    }

    public static void ConfigureChoice(GameObject button)
    {
        var layout = button.GetComponent<LayoutElement>();
        if (layout == null) layout = button.AddComponent<LayoutElement>();
        layout.minHeight = 72; layout.preferredHeight = 72;
        Image paper = button.GetComponent<Image>();
        Button control = button.GetComponent<Button>();
        var choiceLabel=button.GetComponentInChildren<Text>();
        UiClickAudio.Hook(control,choiceLabel!=null&&choiceLabel.text!="← Назад"&&choiceLabel.text!="Ещё ответы →");
        if (control != null && paper != null)
        {
            var reply=button.GetComponentInChildren<Text>();string asset=reply!=null&&reply.text.Length>48?"answer-wide":button.transform.GetSiblingIndex()%2==0?"answer-short-a":"answer-short-b";
            var answer=Resources.Load<Sprite>("Demo/UI/"+asset);
            if(answer!=null){paper.sprite=answer;paper.type=Image.Type.Sliced;paper.pixelsPerUnitMultiplier=answer.rect.height/72f;}
            paper.enabled = true;
            paper.color = Color.white;
            paper.raycastTarget = true;
            control.targetGraphic = paper;
            control.transition = Selectable.Transition.ColorTint;
            var colors = control.colors;
            colors.normalColor = new Color(1f, .97f, .9f);
            colors.highlightedColor = new Color(.9f, .8f, .62f);
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = new Color(.79f, .68f, .51f);
            colors.colorMultiplier = 1;
            control.colors = colors;
        }
        Text text = button.GetComponentInChildren<Text>();
        if (text != null)
        {
            text.fontSize = 23; text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 21; text.resizeTextMaxSize = 23;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.alignment = TextAnchor.MiddleLeft;
            text.color = Ink;
            var shadow = text.GetComponent<Shadow>();
            if (shadow != null) shadow.enabled = false;
            text.raycastTarget = false;
            text.rectTransform.anchorMin = Vector2.zero; text.rectTransform.anchorMax = Vector2.one;
            float sidePadding = paper != null && paper.sprite != null && paper.sprite.name == "answer-wide" ? 30 : 28;
            text.rectTransform.offsetMin = new Vector2(sidePadding, 18); text.rectTransform.offsetMax = new Vector2(-sidePadding, -18);
        }
    }
}
