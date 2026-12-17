using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

public partial class MonstroGame
{
    public VisualTreeAsset missingPage, goblinPage, shiftResultPage, marketPage, cartPage,
        purchaseSuccessPage, pausePage, settingsPage, exitConfirmPage, creditsPage;
    public Texture2D goblinArt;
    public AudioSource musicSource, effectsSource;
    int missing;
    int[] basket = new int[Count];
    string pauseBack = "shift", settingsBack = "pause", shopBack = "inventory";

    bool ModalOrClosed => Array.IndexOf(new[]
        {
            "pause", "settings", "exit-confirm", "credits", "shift-result",
            "market", "cart", "purchase-success", "goblin", "missing"
        }, current) >= 0;

    VisualTreeAsset ExtraAsset(string t) => t switch
    {
        "missing" => missingPage,
        "goblin" => goblinPage,
        "shift-result" => shiftResultPage,
        "market" => marketPage,
        "cart" => cartPage,
        "purchase-success" => purchaseSuccessPage,
        "pause" => pausePage,
        "settings" => settingsPage,
        "exit-confirm" => exitConfirmPage,
        "credits" => creditsPage,
        _ => null
    };

    bool EscapePressed()
    {
#if ENABLE_INPUT_SYSTEM
        return UnityEngine.InputSystem.Keyboard.current != null
            && UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.Escape);
#else
        return false;
#endif
    }

    void Update()
    {
        if (EscapePressed() && root != null && !busy)
        {
            if (current == "slots")
                Go("menu");
            else if (current == "pause")
                Go(pauseBack);
            else if (current == "settings")
                Go(settingsBack);
            else if (current == "exit-confirm")
                Go("pause");
            else
                OpenPause();
        }
    }

    void OpenPause()
    {
        if (busy || current == "menu")
            return;
        if (current == "pause")
        {
            Go(pauseBack);
            return;
        }
        if (current == "settings" || current == "exit-confirm" || current == "credits")
            return;
        pauseBack = current;
        Go("pause");
    }

    bool CheckMissing()
    {
        for (int i = 0; i < Count; i++)
            if (s.stock[i] + s.added[i] < Need[i])
            {
                missing = i;
                Go("missing");
                return true;
            }
        return false;
    }

    void FinishShift()
    {
        s.screen = "shift-result";
        Save();
        Go("shift-result");
    }

    void NextNight(bool menu = false)
    {
        s.night++;
        s.seals = null;
        s.restored = false;
        s.fines = s.lastFine = 0;
        s.visitOrder = null;
        s.advance = s.refundDue = s.lastRefund = s.lastPayment = 0;
        s.visitor = 0;
        s.stage = 2;
        s.opening = s.money;
        s.successes = s.errors = s.refusals = s.refunds = s.urgent = s.revenue = 0;
        s.pending = s.bad = s.verified = s.mixed = false;
        s.added = new int[Count];
        s.screen = "shift";
        Save();
        Go(menu ? "menu" : "shift");
    }

    void OpenShop(string back)
    {
        shopBack = back;
        basket = new int[Count];
        if (back == "missing")
            basket[missing] = Math.Max(1, Need[missing] - s.added[missing] - s.stock[missing]);
        Go("goblin");
    }

    void SetupExtra(string t)
    {
        AddIcons();
        switch (t)
        {

            case "inventory":
                for (int i = 0; i < Count; i++)
                {
                    Text("qty-" + i, s.stock[i].ToString());
                    Text("status-" + i,
                        s.stock[i] == 0
                            ? "Закончился"
                            : s.stock[i] == 1
                            ? "Критический остаток"
                            : s.stock[i] < 4
                            ? "Мало"
                            : "В наличии");
                    view.Q<Label>("qty-" + i).EnableInClassList("danger", s.stock[i] == 0);
                }
                Text("notice", "Срочная покупка у гоблина: цена ×2.");
                Btn("back", () => Go(inventoryBack));
                Btn("shop", () => OpenShop("inventory"));
                break;

            case "missing":
                SetupAdvance();
                Art("missing-art", ItemArt(missing));
                Text("heading", "Банка пуста");
                Text("need", "Нужен ингредиент: " + names[missing]);
                Text("shortage",
                    $"{s.stock[missing]} на полке / {Math.Max(0, Need[missing] - s.added[missing])} требуется");
                Text("cost", $"У гоблина {prices[missing] * RushMultiplier} монет / вечером {prices[missing]} монет");
                Btn("back", () => Go("recipe"));
                Btn("shop", () => OpenShop("missing"));
                break;

            case "goblin":
            case "market":

            case "cart":
                SetupShop(t);
                break;

            case "shift-result":
                Text("stats",
                    $"{s.visitor} посетителей\n\n{s.successes} успешных лечений\n\n{s.errors} ошибок\n\n{s.refusals} корректных отказов");
                Text("ledger",
                    $"На начало смены: {s.opening}\nОплата лекарств: +{s.revenue}\nВозвраты: −{s.refunds}\nСрочные закупки: −{s.urgent}\nШтрафы: −{s.fines}");
                Text("total", $"В кассе на утро: {s.money} монет");
                Btn("next", () =>
                {
                    basket = new int[Count];
                    Go("market");
                });
                break;

            case "purchase-success":
                Text("sub", $"Списано {s.paid} монет · Остаток {s.money}");
                for (int i = 0; i < Count; i++)
                    Text("qty-" + i, $"+{s.delivered[i]} ед. → всего {s.stock[i]} ед.");
                Btn("next", () => NextNight());
                Btn("back", () => NextNight(true));
                break;

            case "pause":
                Text("info", $"Ночь {s.night:00} · Посетитель {s.visitor + 1}");
                Btn("resume", () => Go(pauseBack));
                Btn("settings", () =>
                {
                    settingsBack = "pause";
                    Go("settings");
                });
                Btn("help", () => Text("info",
                    "Изучите рецепт, проверьте печать, добавьте ингредиенты и удерживайте кнопку смешивания."));
                Btn("exit", () => Go("exit-confirm"));
                break;

            case "settings":
                SetupSettings();
                break;

            case "exit-confirm":
                Btn("back", () => Go("pause"));
                Btn("exit", () =>
                {
                    s = new State();
                    Go("menu");
                });
                break;

            case "credits":
                Btn("back", () => Go("menu"));
                break;
        }
    }

    const int RushMultiplier = 2;
    const int ServiceFee = 14;
    const int AdvanceFee = 10;

    static int Cost(int[] amounts)
    {
        int sum = 0;
        for (int i = 0; i < Count; i++)
            sum += prices[i] * amounts[i];
        return sum;
    }

    int Payment => Cost(Need) + ServiceFee;

    int Refund(int requested)
    {
        int amount = Math.Min(s.money, requested);
        s.money -= amount;
        s.refunds += amount;
        return amount;
    }

    void SetupAdvance()
    {
        var shortage = new int[Count];
        for (int i = 0; i < Count; i++)
            shortage[i] = Math.Max(0, Need[i] - s.added[i] - s.stock[i]);

        int cost = Cost(shortage);
        var button = view.Q<Button>("advance");
        if (cost == 0 || s.advance > 0 || cost * RushMultiplier <= s.money)
        {
            button.style.display = DisplayStyle.None;
            return;
        }

        // Supply only the missing doses. The clinic deducts their cost on delivery.
        int deduction = cost + AdvanceFee;
        Text("sub", $"Клиника может выдать недостающее. Из оплаты удержат {deduction} монет, останется {Payment - deduction}.");
        Btn("advance", () =>
        {
            s.advance = deduction;
            for (int i = 0; i < Count; i++)
                s.stock[i] += shortage[i];
            Go("alchemy");
        }, "Взять у клиники");
    }

    int Total(bool urgent)
    {
        return Cost(basket) * (urgent ? RushMultiplier : 1);
    }

    void SetupShop(string t)
    {
        bool urgent = t == "goblin";
        Text("sub", urgent ? "Розница · Наценка ×2" : "Обычные цены · Доставка к следующей ночи");
        for (int i = 0; i < Count; i++)
        {
            int j = i;
            Btn("minus-" + i, () =>
            {
                basket[j] = Math.Max(0, basket[j] - 1);
                RefreshShop(t);
            });
            Btn("plus-" + i, () =>
            {
                basket[j] = Math.Min(999, basket[j] + 1);
                RefreshShop(t);
            });
        }
        Btn("back", () => Go(urgent ? shopBack : t == "cart" ? "market" : "shift-result"));
        Btn("fill", () =>
        {
            for (int i = 0; i < Count; i++)
                basket[i] = Math.Max(0, OpeningStock[i] - s.stock[i]);
            RefreshShop(t);
        });
        Btn("pay", () =>
        {
            int total = Total(urgent);
            if (t == "market")
            {
                if (total == 0)
                    NextNight();
                else
                    Go("cart");
                return;
            }
            if (total <= 0 || total > s.money)
                return;
            s.money -= total;
            for (int i = 0; i < Count; i++)
                s.stock[i] += basket[i];
            if (urgent)
            {
                s.urgent += total;
                Go(shopBack == "missing" ? "alchemy" : "inventory");
            }
            else
            {
                s.paid = total;
                s.delivered = (int[])basket.Clone();
                s.screen = "purchase-success";
                Save();
                Go("purchase-success");
            }
            basket = new int[Count];
        });
        RefreshShop(t);
    }

    void RefreshShop(string t)
    {
        bool urgent = t == "goblin";
        int total = Total(urgent);
        for (int i = 0; i < Count; i++)
        {
            Text("qty-" + i, basket[i].ToString());
            Text("price-" + i, (prices[i] * (urgent ? RushMultiplier : 1)).ToString());
            Text("remaining-" + i, $"На полке {s.stock[i]} → {s.stock[i] + basket[i]}");
            view.Q<Button>("minus-" + i).SetEnabled(basket[i] > 0);
        }
        Text("total", $"{total} монет");
        Text("balance",
            total > s.money
                ? $"Не хватает: {total - s.money} монет" : $"После оплаты: {s.money - total} монет");
        view.Q<Label>("balance").EnableInClassList("danger", total > s.money);
        int units = 0;
        for (int i = 0; i < Count; i++)
            units += basket[i];
        Text("stock-after", $"В корзине с обеих полок: {units} ед.");
        var b = view.Q<Button>("pay");
        b.text = t == "market"
            ? (total == 0 ? "Дальше без закупки →" : "Перейти в корзину →")
            : total > s.money ? "Недостаточно монет" : $"Оплатить {total} монет →";
        b.SetEnabled(t == "market" || (total > 0 && total <= s.money));
        if (urgent)
            Text("heading", total > s.money ? "У Грыза в долг не дают" : "Срочная закупка у Грыза");
    }

    void ApplySettings()
    {
        AudioListener.volume = PlayerPrefs.GetFloat("mc-volume", 80) / 100;
        if (musicSource)
            musicSource.volume = PlayerPrefs.GetFloat("mc-music", 55) / 100;
        if (effectsSource)
            effectsSource.volume = PlayerPrefs.GetFloat("mc-effects", 90) / 100;
        Screen.fullScreen = PlayerPrefs.GetInt("mc-fullscreen", 1) == 1;
    }

    void SetupSettings()
    {
        foreach (var n in new[] { "volume", "music", "effects" })
        {
            var slider = view.Q<Slider>(n);
            slider.value = PlayerPrefs.GetFloat("mc-" + n, n == "volume" ? 80 : n == "music" ? 55 : 90);
            Text(n + "-value", $"{slider.value:0}%");
            slider.RegisterValueChangedCallback(e => Text(n + "-value", $"{e.newValue:0}%"));
        }
        foreach (var n in new[] { "fullscreen", "hints", "subtitles" })
            view.Q<Toggle>(n).value = PlayerPrefs.GetInt("mc-" + n, 1) == 1;
        var lang = view.Q<DropdownField>("language");
        lang.choices = new List<string> { "Русский" };
        lang.index = 0;
        Btn("back", () => Go(settingsBack));
        Btn("save", () =>
        {
            foreach (var n in new[] { "volume", "music", "effects" })
                PlayerPrefs.SetFloat("mc-" + n, view.Q<Slider>(n).value);
            foreach (var n in new[] { "fullscreen", "hints", "subtitles" })
                PlayerPrefs.SetInt("mc-" + n, view.Q<Toggle>(n).value ? 1 : 0);
            PlayerPrefs.Save();
            ApplySettings();
            Go(settingsBack);
        });
    }
}
