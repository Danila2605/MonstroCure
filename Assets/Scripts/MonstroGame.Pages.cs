using System;
using System.IO;

using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.InputSystem;

public partial class MonstroGame
{
    const int Count = 10;
    int slot;
    bool creating;

    string SlotPath(int i) => Path.Combine(Application.persistentDataPath, i == 0 ? "monstro.json" : $"monstro-{i + 1}.json");
    string PathSave => SlotPath(slot);

    State ReadSlot(int i)
    {
        string file = SlotPath(i);
        foreach (string path in new[] { file, file + ".bak" })
        {
            if (!File.Exists(path))
                continue;
            try
            {
                var data = JsonUtility.FromJson<State>(File.ReadAllText(path));
                if (data == null || data.stock == null || data.added == null ||
                    data.stage < 1 || data.stage > 3 || data.night < 1 ||
                    data.visitor < 0 || data.visitor > 9 ||
                    (data.stock.Length != Count && data.stock.Length != 5 && data.stock.Length != 3) ||
                    data.added.Length != data.stock.Length ||
                    Array.IndexOf(new[] { "shift", "recipe", "result", "shift-result", "purchase-success" }, data.screen) < 0)
                    continue;
                int oldCount = data.stock.Length;
                if (oldCount < Count)
                {
                    Array.Resize(ref data.stock, Count);
                    Array.Resize(ref data.added, Count);
                    Array.Copy(OpeningStock, oldCount, data.stock, oldCount, Count - oldCount);
                }
                // Existing mid-shift saves retain the original seal order.
                if (data.seals == null || data.seals.Length != VisitsPerNight)
                    data.seals = new[] { 0, 0, 0, 7, 0, 0, 0, 7, 0 };
                if (data.pending && data.refundDue == 0)
                    data.refundDue = 90;
                if (data.money < 0)
                    data.money = 0;
                Array.Resize(ref data.delivered, Count);
                return data;
            }
            catch (Exception e)
            {
                Debug.LogWarning(e.Message);
            }
        }
        return null;
    }

    void OpenSlots(bool fresh)
    {
        creating = fresh;
        Go("slots");
    }

    void DeleteSlot(int index)
    {
        if (busy || current != "slots")
            return;

        string path = SlotPath(index);
        try
        {
            // ReadSlot falls back to the backup, so remove the main file last.
            File.Delete(path + ".tmp");
            File.Delete(path + ".bak");
            File.Delete(path);
        }
        catch (Exception e)
        {
            Debug.LogWarning(e.Message);
            ShowSlots(message: $"Не удалось удалить сохранение из слота {index + 1:00}. Проверьте доступ к файлам.");
            return;
        }

        if (slot == index)
            s = new State();

        ShowSlots(message: $"Слот {index + 1:00} освобождён.");
    }

    void ShowSlots(int deleting = -1, string message = null)
    {
        view.Clear();
        var title = new Label(creating ? "Новая игра" : "Выбор сохранения");
        title.AddToClassList("heading");
        view.Add(title);
        var hint = new Label(message ?? (creating
            ? "Выберите место для новой истории"
            : "Смена продолжается с последней контрольной точки"));
        hint.AddToClassList("subtitle");
        view.Add(hint);
        var row = new VisualElement();
        row.AddToClassList("row");
        row.AddToClassList("grow");
        view.Add(row);
        for (int i = 0; i < 3; i++)
        {
            int index = i;
            State data = ReadSlot(i);
            bool occupied = data != null || File.Exists(SlotPath(i)) || File.Exists(SlotPath(i) + ".bak");
            var card = new VisualElement();
            card.AddToClassList("card");
            card.AddToClassList("grow");
            row.Add(card);
            var number = new Label($"СЛОТ  {i + 1:00}");
            number.AddToClassList("muted");
            card.Add(number);
            if (deleting != index)
            {
                var avatar = new VisualElement();
                avatar.AddToClassList("avatar");
                var image = data == null ? "moon" : HealthyPortraits[index];
                avatar.style.backgroundImage = new StyleBackground(Resources.Load<Texture2D>("Watercolor/" + image));
                card.Add(avatar);
            }
            var info = new Label(data == null ? occupied ? "Файл повреждён" : "Свободно" :
                $"{data.player}\n\nНочь {data.night:00}  ·  {data.money} монет\n" +
                (data.visitor == 9 ? "Смена завершена" : data.stage < 3 ? "До открытия" : $"Посетитель {data.visitor + 1} из 9"));
            info.enableRichText = false;
            info.AddToClassList("section");
            card.Add(info);
            if (deleting == index)
            {
                info.text = data == null
                    ? "Удалить повреждённое сохранение?"
                    : $"Удалить сохранение?\n{data.player} · Ночь {data.night:00}";
                var warning = new Label("Резервная копия тоже будет удалена. Восстановить прогресс не получится.");
                warning.AddToClassList("subtitle");
                card.Add(warning);
                var confirm = new Button(() => DeleteSlot(index)) { text = "Да, удалить" };
                confirm.AddToClassList("danger");
                card.Add(confirm);
                card.Add(new Button(() => ShowSlots()) { text = "Отмена" });
                continue;
            }

            var choose = new Button { text = creating ? occupied ? "Заменить…" : "Начать игру" : "Загрузить" };
            choose.SetEnabled(creating || data != null);
            if (!creating || !occupied)
                choose.AddToClassList("primary");
            card.Add(choose);
            if (occupied)
            {
                var remove = new Button(() =>
                {
                    if (!busy)
                        ShowSlots(deleting: index);
                }) { text = "Удалить сохранение" };
                remove.AddToClassList("danger");
                card.Add(remove);
            }

            bool confirmed = false;
            choose.clicked += () =>
            {
                if (busy)
                    return;
                if (creating && occupied && !confirmed)
                {
                    confirmed = true;
                    choose.text = "Да, перезаписать";
                    info.text = "Заменить сохранение?\nПрежняя история будет потеряна.";
                    info.AddToClassList("danger");
                    return;
                }
                slot = index;
                s = creating ? new State() : data;
                basket = new int[Count];
                Go(s.screen);
            };
        }
        view.Add(new Button(() => Go("menu")) { text = "В главное меню" });
    }

    void SetupName()
    {
        if (s.stage != 0)
            return;
        var field = view.Q<TextField>("player-name");
        field.isReadOnly = false;
        field.isDelayed = false;
        field.SetValueWithoutNotify(s.player);

        // Keep the frame on the outer field, including when Unity changes its input classes.
        Color ink = new Color32(23, 78, 72, 255);
        field.style.backgroundColor = Color.clear;
        field.style.backgroundImage = StyleKeyword.None;
        field.style.color = ink;
        field.Query<VisualElement>().ForEach(child =>
        {
            if (child == field)
                return;
            child.style.backgroundImage = StyleKeyword.None;
            child.style.backgroundColor = Color.clear;
            child.style.color = ink;
            if (child is TextElement text)
            {
                text.style.fontSize = 26;
                text.style.minHeight = 28;
                text.style.unityTextAlign = TextAnchor.MiddleCenter;
            }
        });

        bool HasFocus()
        {
            var focused = field.focusController?.focusedElement as VisualElement;
            return focused == field || (focused != null && field.Contains(focused));
        }


        // Unity places the native caret at the text origin when there are no glyphs.
        var emptyCaret = new VisualElement { pickingMode = PickingMode.Ignore };
        emptyCaret.AddToClassList("empty-name-caret");
        field.Add(emptyCaret);
        float blinkStart = 0;
        void UpdateCaret(bool focused)
        {
            bool empty = string.IsNullOrEmpty(field.value);
            field.EnableInClassList("empty-name", empty);
            emptyCaret.style.display = empty && focused ? DisplayStyle.Flex : DisplayStyle.None;
            blinkStart = Time.unscaledTime;
            emptyCaret.style.opacity = 1;
        }
        field.RegisterCallback<FocusInEvent>(_ => UpdateCaret(true));
        field.RegisterCallback<FocusOutEvent>(_ => UpdateCaret(false));
        emptyCaret.schedule.Execute(() =>
        {
            if (emptyCaret.style.display.value == DisplayStyle.Flex)
                emptyCaret.style.opacity = (Time.unscaledTime - blinkStart) % 1f < .55f ? 1 : 0;
        }).Every(50);
        UpdateCaret(HasFocus());

        // Native editing gets priority. Only apply text missed by the panel.
        Keyboard keyboard = null;
        string pending = "";
        int receivedFrame = -1;
        int editedFrame = -1;
        field.RegisterValueChangedCallback(change =>
        {
            s.player = change.newValue;
            UpdateCaret(HasFocus());
            editedFrame = Time.frameCount;
            pending = "";
        });

        void Receive(char c)
        {
            if (busy || !HasFocus() || !field.enabledInHierarchy ||
                char.IsControl(c) || char.IsSurrogate(c) || keyboard?.ctrlKey.isPressed == true)
                return;
            if (pending.Length == 0)
                receivedFrame = Time.frameCount;
            pending += c;
        }

        void Flush()
        {
            if (pending.Length == 0 || receivedFrame == Time.frameCount)
                return;
            string chars = pending;
            pending = "";
            if (busy || !HasFocus() || editedFrame >= receivedFrame)
                return;

            string value = field.value ?? "";
            int start = Mathf.Clamp(Math.Min(field.cursorIndex, field.selectIndex), 0, value.Length);
            int end = Mathf.Clamp(Math.Max(field.cursorIndex, field.selectIndex), start, value.Length);
            int available = field.maxLength - value.Length + end - start;
            if (available <= 0)
                return;
            if (chars.Length > available)
                chars = chars.Substring(0, available);
            field.value = value.Remove(start, end - start).Insert(start, chars);
            field.SelectRange(start + chars.Length, start + chars.Length);
        }

        int legacyFrame = -1;
        field.schedule.Execute(() =>
        {
            if (keyboard != Keyboard.current)
            {
                if (keyboard != null)
                    keyboard.onTextInput -= Receive;
                keyboard = Keyboard.current;
                if (keyboard != null)
                    keyboard.onTextInput += Receive;
            }
            Flush();
#if ENABLE_LEGACY_INPUT_MANAGER
            // Read the legacy buffer only if neither of the other paths delivered text.
            if (legacyFrame != Time.frameCount && editedFrame != Time.frameCount &&
                pending.Length == 0 && HasFocus() && !busy)
            {
                legacyFrame = Time.frameCount;
                foreach (char c in Input.inputString)
                    Receive(c);
            }
#endif
        }).Every(1);
        field.RegisterCallback<DetachFromPanelEvent>(_ =>
        {
            if (keyboard != null)
                keyboard.onTextInput -= Receive;
        });
    }

    void FocusName()
    {
        var field = view.Q<TextField>("player-name");
        field.Focus();
        field.SelectAll();
    }

    Texture2D ItemArt(int index)
    {
        return Resources.Load<Texture2D>("Watercolor/item" + index);
    }

    void AddIcons()
    {
        if (view.Q("item-0") == null)
            return;
        for (int i = 0; i < Count; i++)
            Art("icon-" + i, ItemArt(i));

        void Select(int page)
        {
            for (int i = 0; i < Count; i++)
                view.Q("item-" + i).style.display = i / 5 == page ? DisplayStyle.Flex : DisplayStyle.None;
            for (int i = 0; i < 2; i++)
                view.Q<Button>("tab-" + i).EnableInClassList("primary", i == page);
        }

        Btn("tab-0", () => Select(0));
        Btn("tab-1", () => Select(1));
        int start = current == "goblin" && shopBack == "missing" ? missing : 0;
        if (current == "alchemy")
            start = Array.FindIndex(Need, amount => amount > 0);
        Select(start / 5);
    }

    void SetupAtlas()
    {
        AddIcons();
        int selected = -1;
        var confirm = view.Q<Button>("confirm");
        confirm.SetEnabled(false);

        void SelectIngredient(int index)
        {
            if (selected >= 0)
            {
                var previous = view.Q("item-" + selected);
                previous.RemoveFromClassList("selected");
                previous.RemoveFromClassList("rejected");
            }
            selected = index;
            view.Q("item-" + index).AddToClassList("selected");
            Text("selection", names[index]);
            confirm.SetEnabled(true);
        }

        for (int i = 0; i < Count; i++)
        {
            int index = i;
            Btn("item-" + i, () => SelectIngredient(index));
        }

        Btn("back", () => Go("recipe"));
        Btn("confirm", () =>
        {
            if (selected < 0)
                return;
            if (selected != HiddenIngredient)
            {
                view.Q("item-" + selected).RemoveFromClassList("selected");
                view.Q("item-" + selected).AddToClassList("rejected");
                Text("selection", "Не подходит. Спросите пациента.");
                confirm.SetEnabled(false);
                return;
            }
            s.restored = true;
            Go("recipe");
        });
    }

    void ShowPrescription()
    {
        int row = 0;
        for (int i = 0; i < Count; i++)
        {
            if (Need[i] == 0)
                continue;
            bool hidden = Damaged && i == HiddenIngredient;
            Art("dose-art-" + row, hidden ? Resources.Load<Texture2D>("Watercolor/lens") : ItemArt(i));
            Text("dose-" + row, $"{(hidden ? "???" : names[i])} ×{Need[i]}");
            row++;
        }
        Text("payment", $"Оплата · {Payment} монет");
        DrawSeal();
    }
}
