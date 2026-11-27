using System;
using System.Collections;
using System.Linq;
using UnityEngine;

public sealed partial class DemoDirector
{
    private bool paperBack, flashlightOn;
    private string viewedPaper;
    private float uvHoldStarted = -1f;
    private Vector2 documentScroll;
    private Texture2D flashlightIcon, flashlightBeam;
    private AudioClip uvTick;

    private bool HasFlashlight => Flags.Contains("uv_flashlight") || Flags.Contains("duck_pass");

    private void NewOrderMenu()
    {
        movement.HoldDialogueOverview();
        var node = Node(order.speaker, "Что вы хотите уточнить?");
        foreach (var branch in order.branches)
        {
            var chosen = branch;
            node.choices.Add(Choice(branch.label, () => Say(order.speaker, new[]{chosen.answer}, () =>
            {
                var followup = Node(order.speaker, "Как оформим?");
                foreach (var id in chosen.options)
                {
                    var option = order.options.First(x => x.id == id);
                    followup.choices.Add(Choice(option.label, () => SelectOrder(option)));
                }
                dialogue.StartDialogue(followup);
            })));
        }
        dialogue.StartDialogue(node);
    }

    private IEnumerator NewImpScene(bool second)
    {
        if(second)yield return new WaitUntil(()=>Flags.Contains("after_boy_read")&&Mode=="room"&&!dialogue.IsDialogueActive&&!movement.HasFocus);
        while(Mode!="room" || dialogue.IsDialogueActive)yield return null;
        sequenceDone = false;
        var door = taskCycle.Door;
        yield return door.WaitForPlayer();
        door.SetOpen(true);
        if(imp!=null)imp.gameObject.SetActive(true);
        yield return new WaitForSecondsRealtime(.35f);
        door.SetOpen(false);
        if(second)
        {
            Results.TryGetValue("burial_choice", out string answer);
            if (answer == null) Results.TryGetValue("burial", out answer);
            string question = answer == "storage" || answer == "delay"
                ? "Что по твоему договору носят закапывать?"
                : "Мальчик сказал, что у тебя моё лицо. Что ещё ты подписал за меня?";
            Say("Вы",new[]{question},()=>Say("Имп",new[]{"Тебе ведь хватало первой страницы.","На. Теперь хотя бы знаешь, у кого спросить."},()=>{AddDocument("contract_end");sequenceDone=true;}));
        }
        else
        {
            Say("Имп",new[]{Content.imp.intro,Content.imp.reveal},()=>
            {
                movement.HoldDialogueOverview();
                var first=Node("Имп","Что скажешь?");
                foreach(var entry in Content.imp.branches)
                {
                    var branch=entry;
                    first.choices.Add(Choice(branch.label,()=>Say("Имп",new[]{branch.answer},()=>
                    {
                        movement.HoldDialogueOverview();
                        var next=Node("Имп","Слушаю.");
                        foreach(var entry2 in branch.followups)
                        {
                            var q=entry2;
                            next.choices.Add(Choice(q.label,()=>Say("Имп",new[]{q.answer,Content.imp.outro},()=>{AddDocument("contract_night");sequenceDone=true;})));
                        }
                        dialogue.StartDialogue(next);
                    })));
                }
                dialogue.StartDialogue(first);
            });
        }
        yield return new WaitUntil(()=>sequenceDone);
        if(imp!=null)imp.gameObject.SetActive(false);
        movement.ResetZoom();
        if(!second)
        {
            Flags.Add("lamp_broken");
            FindObjectOfType<RoomLamp>().BreakForStory(true);
        }
    }

    private void DrawRevisionControls()
    {
        if (Mode != "room" || dialogue.IsDialogueActive || movement.HasFocus || machine.IsFocused) return;
        float scale = RoomReadableUi.Scale;
        if (order?.papers != null && Flags.Contains(order.id + "_met"))
        {
            for (int i = 0; i < order.papers.Length; i++)
            {
                string id = order.papers[i];
                if (RoomReadableUi.PaperButton(new Rect(20 * scale, (100 + i * 52) * scale, 240 * scale, 45 * scale),
                    Content.documents.First(x => x.id == id).title)) InspectDocument(id);
            }
        }
        else if (order == null && Results.ContainsKey("burial") && !Flags.Contains("after_boy_read"))
        {
            string id = Flags.Contains("old_case_copy") ? "old_case_copy" : "old_tag_folded";
            if (RoomReadableUi.PaperButton(new Rect(20 * scale, 100 * scale, 245 * scale, 44 * scale), "Перечитать талон"))
                InspectDocument(id);
        }

        string hint = Flags.Contains("lamp_broken") && !Flags.Contains("duck_met") ? "Проверьте выключатель." :
            Results.ContainsKey("burial") && !Flags.Contains("after_boy_read") ? "Перечитайте талон на столе или в архиве." : null;
        if (hint != null)
            GUI.Label(new Rect(24 * scale, Screen.height - 72 * scale, 435 * scale, 46 * scale), hint, ReaderCaption(19 * scale));

        if (Flags.Contains("new_goal") && !Flags.Contains("shift_finished") && Step < Content.flow.Length && Content.flow[Step] == "ending" &&
            RoomReadableUi.PaperButton(new Rect(Screen.width - 265 * scale, 20 * scale, 245 * scale, 48 * scale), "Закончить смену"))
            Flags.Add("shift_finished");
    }

    private void DrawRevisionDocument(DemoDocument doc, Rect area)
    {
        if (viewedPaper != doc.id)
        {
            viewedPaper = doc.id;
            paperBack = false;
            uvHoldStarted = -1f;
            documentScroll = Vector2.zero;
        }

        Flags.Add(doc.id + "_read");
        if (doc.id == "contract_end" && !Flags.Contains("new_goal")) { AddDocument("new_goal"); Save(); }
        if ((doc.id == "old_case_copy" || doc.id == "old_tag_folded") && order == null && Results.ContainsKey("burial"))
            Flags.Add("after_boy_read");

        DrawReadablePaper(doc, area);
        DrawFlashlight(area);
        UpdateVerification();

        string caption = null;
        if (!string.IsNullOrEmpty(doc.uvPng))
        {
            string found = doc.id + (paperBack ? "_back" : "_moon");
            if (Flags.Contains(found))
                caption = "Найденная метка · " + (paperBack ? doc.moonBack : doc.moon);
            else if (flashlightOn && !Flags.Contains("uv_first_read"))
                caption = "Посветите на бумагу";
        }
        if (doc.id == "old_tag_even" && Flags.Contains("old_tag_even_moon"))
            caption = "Двор в талоне не совпадает с архивной записью.";
        if ((doc.id == "old_tag_folded" || doc.id == "old_case_copy") && Flags.Contains("old_tag_folded_back"))
            caption = doc.footer;
        if (Mode == "archive" && order?.id == "duck" && Flags.Contains("duck_pass_moon") &&
            !Flags.Contains("duck_verified") && doc.id != "duck_pass")
            caption = "В этой бумаге нет метки «БИРКА КЛЮЧ».";
        if (doc.error && !string.IsNullOrEmpty(doc.text))
            caption = "Напечатано: " + doc.text;
        if (caption != null)
            GUI.Label(new Rect(area.x, area.yMax + 5, area.width, Screen.height - area.yMax - 5),
                caption, ReaderCaption(21 * RoomReadableUi.Scale));
    }

    private void UpdateVerification()
    {
        if (!Flags.Contains("duck_verified") && Flags.Contains("duck_pass_moon") && Flags.Contains("o3_journal_read"))
        {
            Flags.Add("duck_verified");
            Save();
        }
        if (!Flags.Contains("burial_verified") && Flags.Contains("old_burial_form_moon") &&
            Flags.Contains("yard_register_read") && Flags.Contains("old_tag_folded_moon") && Flags.Contains("old_tag_folded_back"))
        {
            Flags.Add("burial_verified");
            AddDocument("burial_contract_mark");
            Save();
        }
    }

    private static GUIStyle ReaderCaption(float size)
    {
        var style = RoomReadableUi.PaperLabel(Mathf.RoundToInt(size), FontStyle.Bold);
        RoomReadableUi.SetTextColor(style, new Color(.93f, .89f, .80f));
        style.alignment = TextAnchor.MiddleCenter;
        style.wordWrap = true;
        return style;
    }

    private Texture2D DocumentImage(DemoDocument doc)
    {
        if (doc.id == "work_log" && !Flags.Contains("work_log_witness") && Flags.Contains("wife_call"))
            return PaperTexture("Documents/Revision/work_log_personal.png");

        string orderId = doc.id == "duck_filing" ? "duck" : doc.id == "old_burial_work" ? "burial" : null;
        if (!doc.error && orderId != null && Results.TryGetValue(orderId, out string outcome))
        {
            Texture2D printed = PaperTexture(doc.png?.Replace(".png", "_" + outcome + ".png"));
            if (printed != null) return printed;
        }
        return PaperTexture(doc.png ?? (doc.error ? "Documents/Revision/old_burial_work.png" : null));
    }

    private static Texture2D PaperTexture(string path)
    {
        if (string.IsNullOrEmpty(path)) return null;
        path = path.Replace((char)92,'/').Replace(".png", "");
        return Resources.Load<Texture2D>(path.StartsWith("Demo/") ? path : "Demo/" + path);
    }

    private void DrawReadablePaper(DemoDocument doc, Rect area)
    {
        Texture2D image = paperBack ? PaperTexture(doc.backPng) : DocumentImage(doc);
        float scale = RoomReadableUi.Scale;
        float aspect = image != null ? image.width / (float)image.height : 1.65f;
        if (doc.id == "daughter_letter") aspect = 1059f / 1351f;
        float contentWidth = area.width - 20 * scale;
        bool detailedPage = aspect < 1f && doc.id != "o3_journal" && doc.id != "yard_register";
        float width = Mathf.Min(contentWidth, aspect * area.height * (detailedPage ? 1.38f : 1f));
        float height = width / aspect;
        float contentHeight = Mathf.Max(height, area.height - 4);
        Rect sheet = new Rect((contentWidth - width) * .5f, (contentHeight - height) * .5f, width, height);

        bool viewportHit = area.Contains(Event.current.mousePosition);
        documentScroll = GUI.BeginScrollView(area, documentScroll, new Rect(0, 0, contentWidth, contentHeight));
        if (doc.id == "daughter_letter") DrawAssembledLetter(sheet);
        else if (image != null) GUI.DrawTexture(sheet, image, ScaleMode.StretchToFill);
        else
        {
            Color color = GUI.color;
            GUI.color = new Color(.88f, .82f, .69f);
            GUI.DrawTexture(sheet, Texture2D.whiteTexture);
            GUI.color = color;
        }
        if (doc.error)
        {
            var stamp = PaperTexture("Documents/Revision/error_stamp.png");
            if (stamp != null)
            {
                float stampWidth = sheet.width * .76f;
                float stampHeight = stampWidth * stamp.height / stamp.width;
                GUI.DrawTexture(new Rect(sheet.center.x - stampWidth * .5f, sheet.center.y - stampHeight * .5f,
                    stampWidth, stampHeight), stamp);
            }
        }
        if (HasFlashlight && flashlightOn && viewportHit)
            DrawUvLight(doc, sheet, area.size);
        else if (Event.current.type == EventType.Repaint)
            uvHoldStarted = -1f;

        if (!string.IsNullOrEmpty(doc.backPng) && (paperBack || Flags.Contains(doc.id + "_moon") || doc.id == "old_case_copy"))
        {
            float buttonWidth = Mathf.Min(120 * scale, sheet.width * .28f);
            var corner = new Rect(sheet.xMax - buttonWidth - 12 * scale, sheet.yMin + 9 * scale, buttonWidth, 33 * scale);
            if (RoomReadableUi.PaperButton(corner, paperBack ? "Лицевая" : "Оборот ↶"))
            {
                paperBack = !paperBack;
                uvHoldStarted = -1f;
            }
        }
        GUI.EndScrollView();
    }

    private void DrawFlashlight(Rect area)
    {
        if (!HasFlashlight) return;
        if (flashlightIcon == null) flashlightIcon = PaperTexture("Documents/Revision/uv_flashlight.png");
        float width = Mathf.Min(Screen.width * .105f, 130 * RoomReadableUi.Scale);
        Rect icon = new Rect(area.xMax + 12, area.center.y - width * .5f, width, width);
        Color previous = GUI.color;
        if (!flashlightOn && !icon.Contains(Event.current.mousePosition)) GUI.color = new Color(.83f, .83f, .87f);
        if (flashlightIcon != null)
        {
            GUI.DrawTexture(icon, flashlightIcon, ScaleMode.ScaleToFit);
            if (GUI.Button(icon, new GUIContent("", "УФ-фонарик"), GUIStyle.none)) ToggleFlashlight();
        }
        else if (RoomReadableUi.PaperButton(icon, "УФ-фонарь")) ToggleFlashlight();
        GUI.color = previous;
        GUI.Label(new Rect(icon.x - 10, icon.yMax, icon.width + 20, 30 * RoomReadableUi.Scale),
            flashlightOn ? "УФ включён" : "УФ-фонарик", ReaderCaption(17 * RoomReadableUi.Scale));
    }

    private void ToggleFlashlight()
    {
        flashlightOn = !flashlightOn;
        uvHoldStarted = -1f;
        PlayUvTick();
    }

    private void PlayUvTick()
    {
        if (uvTick == null) uvTick = Resources.Load<AudioClip>("RoomAudio/LampSwitch");
        if (uvTick != null) boardPaperAudio.PlayOneShot(uvTick, .23f);
    }

    private void DrawUvLight(DemoDocument doc, Rect sheet, Vector2 viewport)
    {
        if (Event.current.type != EventType.Repaint) return;
        Vector2 pointer = Event.current.mousePosition;
        float radius = sheet.width * .125f;
        if (flashlightBeam == null)
        {
            const int size = 96;
            flashlightBeam = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float r = new Vector2(x + .5f - size * .5f, y + .5f - size * .5f).magnitude / (size * .5f);
                pixels[y * size + x] = new Color32(183, 174, 234, (byte)Mathf.RoundToInt(114 * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.05f, 1f, r)))));
            }
            flashlightBeam.SetPixels32(pixels);
            flashlightBeam.Apply(false, true);
        }

        Color previous = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, sheet.Contains(pointer) ? .83f : .21f);
        GUI.DrawTexture(new Rect(pointer.x - radius, pointer.y - radius, radius * 2, radius * 2), flashlightBeam);
        GUI.color = previous;

        var ink = PaperTexture(paperBack ? doc.backUvPng : doc.uvPng);
        var field = paperBack ? doc.backUvRect : doc.uvRect;
        if (ink == null || field == null || field.Length != 4) { uvHoldStarted = -1f; return; }
        DrawMaskedInk(sheet, pointer, radius, ink);

        Rect mark = new Rect(sheet.x + field[0] * sheet.width, sheet.y + field[1] * sheet.height,
            field[2] * sheet.width, field[3] * sheet.height);
        string found = doc.id + (paperBack ? "_back" : "_moon");
        Rect visible = new Rect(documentScroll, viewport);
        Vector2 farCorner = new Vector2(Mathf.Max(Mathf.Abs(mark.xMin - pointer.x), Mathf.Abs(mark.xMax - pointer.x)),
            Mathf.Max(Mathf.Abs(mark.yMin - pointer.y), Mathf.Abs(mark.yMax - pointer.y)));
        if (Flags.Contains(found) || farCorner.sqrMagnitude > radius * radius ||
            !visible.Contains(mark.min) || !visible.Contains(mark.max))
        {
            uvHoldStarted = -1f;
            return;
        }
        if (uvHoldStarted < 0f) uvHoldStarted = Time.unscaledTime;
        if (Time.unscaledTime - uvHoldStarted < .50f) return;
        Flags.Add(found);
        Flags.Add("uv_first_read");
        PlayUvTick();
        Save();
        uvHoldStarted = -1f;
    }

    // Each horizontal slice samples the matching coordinates of the full-size ink PNG.
    private static void DrawMaskedInk(Rect sheet, Vector2 center, float radius, Texture2D ink)
    {
        int step = Mathf.Max(1, Mathf.RoundToInt(radius / 32));
        int end = Mathf.FloorToInt(center.y + radius);
        for (int y = Mathf.CeilToInt(center.y - radius); y < end; y += step)
        {
            float stripEnd = Mathf.Min(end, y + step);
            float distance = Mathf.Max(Mathf.Abs(y - center.y), Mathf.Abs(stripEnd - center.y));
            float halfWidth = Mathf.Sqrt(Mathf.Max(0, radius * radius - distance * distance));
            float left = Mathf.Max(sheet.xMin, center.x - halfWidth);
            float right = Mathf.Min(sheet.xMax, center.x + halfWidth);
            float top = Mathf.Max(sheet.yMin, y);
            float bottom = Mathf.Min(sheet.yMax, stripEnd + .18f);
            if (left >= right || top >= bottom) continue;
            var dest = Rect.MinMaxRect(left, top, right, bottom);
            var uv = new Rect((left - sheet.xMin) / sheet.width, (sheet.yMax - bottom) / sheet.height,
                dest.width / sheet.width, dest.height / sheet.height);
            GUI.DrawTextureWithTexCoords(dest, ink, uv, true);
        }
    }

    private void DrawAssembledLetter(Rect sheet)
    {
        var letter=Content.puzzles.First(x=>x.id=="letter_daughter");
        float scale=sheet.width/letter.sheetWidth;
        foreach(var piece in letter.pieces)
        {
            var image=Resources.Load<Texture2D>(piece.asset);
            if(image!=null)GUI.DrawTexture(new Rect(sheet.x+piece.assembled[0]*scale,sheet.y+piece.assembled[1]*scale,piece.size[0]*scale,piece.size[1]*scale),image,ScaleMode.StretchToFill);
        }
    }

}
