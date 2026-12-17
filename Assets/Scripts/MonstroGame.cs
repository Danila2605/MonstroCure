using System;
using System.IO;
using UnityEngine;
using UnityEngine.UIElements;

public partial class MonstroGame : MonoBehaviour
{
    public PanelRenderer panelRenderer;
    public VisualTreeAsset layout, mainMenu, shift, recipe, atlas, stamp, alchemy, result, inventory;
    public StyleSheet theme;
    public Texture2D shopArt, motiArt, happyArt, angryArt, potArt;

    [Serializable]
    public class State
    {
        public string player = string.Empty;
        public int money = 180, night = 1, visitor = 0, stage = 0;
        public int[] stock = (int[])OpeningStock.Clone();
        public int[] added = new int[Count];
        public int[] seals;
        public int hiddenIngredient = -1;
        public bool secondRoster;
        public int[] visitOrder;
        public int fines, lastFine;
        public int refundDue, advance, lastPayment, lastRefund;
        public bool restored, verified, mixed, pending, bad;
        public int returnAt;
        public int[] delivered = new int[Count];
        public int paid;
        public int opening = 180, successes, errors, refusals, refunds, urgent, revenue;
        public string screen = "shift";
    }

    State s = new State();
    VisualElement root, host, view;
    string current = "menu", inventoryBack = "shift";
    bool busy, holding;
    float progress;
    IVisualElementScheduledItem mixing;
    static readonly string[] names =
    {
        "Болотный мох", "Ночная роса", "Лунная пыль", "Сонный гриб", "Звездоцвет",
        "Янтарная смола", "Морозная мята", "Эхо-кристалл", "Огнеягода", "Перо совы"
    };

    static readonly int[] prices = { 10, 15, 20, 12, 14, 16, 8, 18, 11, 13 };
    static readonly int[] OpeningStock = { 3, 5, 3, 3, 3, 3, 4, 3, 3, 3 };
    int Seal => s.seals != null && s.visitor < s.seals.Length ? s.seals[s.visitor] : 0;
    bool Fake => !s.bad && Seal != 0;
    bool Damaged => !s.restored && s.visitor % 4 == 2;
    const int ForgeryFine = 50;
    bool Fined => Fake && s.mixed;

    private void Awake()
    {
        panelRenderer.RegisterUIReloadCallback(OnUIReload);
    }

    private void OnDestroy()
    {
        panelRenderer.UnregisterUIReloadCallback(OnUIReload);
    }

    void OnUIReload(PanelRenderer renderer, VisualElement rootElement, int version)
    {
        if (!panelRenderer || !layout)
            return;
        root?.UnregisterCallback<GeometryChangedEvent>(FitStage);
        root = rootElement;
        root.Clear();
        root.AddToClassList("root");
        if (theme && !root.styleSheets.Contains(theme))
            root.styleSheets.Add(theme);
        layout.CloneTree(root);
        root.RegisterCallback<GeometryChangedEvent>(FitStage);
        FitStage(null);
        host = root.Q("host");
        root.Q<Button>("menu").clicked += OpenPause;
        root.Q<Button>("nav-shift").clicked += () =>
        {
            if (!ModalOrClosed && s.stage < 3)
                Go("shift");
        };
        root.Q<Button>("nav-recipe").clicked += () =>
        {
            if (!ModalOrClosed
                && s.stage == 3
                && current != "result"
                && !(current == "inventory"
                && inventoryBack == "result"))
                Go("recipe");
        };
        root.Q<Button>("nav-alchemy").clicked += () =>
        {
            if (!ModalOrClosed
                && s.stage == 3
                && s.verified
                && current != "result"
                && !(current == "inventory"
                && inventoryBack == "result"))
                Go("alchemy");
        };
        root.Q<Button>("nav-inventory").clicked += OpenInventory;
        ApplySettings();
        Show("menu");
    }

    void FitStage(GeometryChangedEvent evt)
    {
        var size = root.contentRect.size;
        var stage = root.Q("stage");
        if (stage == null || !(size.x > 0 && size.y > 0))
            return;

        float scale = Mathf.Min(size.x / 1600f, size.y / 900f);
        stage.style.scale = new Scale(new Vector3(scale, scale, 1));
        stage.style.left = (size.x - 1600 * scale) / 2;
        stage.style.top = (size.y - 900 * scale) / 2;
    }

    void OnDisable()
    {
        root?.UnregisterCallback<GeometryChangedEvent>(FitStage);
        mixing?.Pause();
        holding = false;
        busy = false;
        root?.Clear();
    }

    void Save()
    {
        if (s.stage == 0)
            return;
        try
        {
            var tmp = PathSave + ".tmp";
            File.WriteAllText(tmp, JsonUtility.ToJson(s, true));
            if (File.Exists(PathSave))
                File.Copy(PathSave, PathSave + ".bak", true);
            File.Copy(tmp, PathSave, true);
            File.Delete(tmp);
        }
        catch (Exception e)
            {
                Debug.LogWarning(e.Message);
            }
    }

    void OnApplicationPause(bool paused)
    {
        if (paused && s.stage < 3)
            Save();
    }

    void OnApplicationQuit()
    {
    }

    void Text(string id, string text)
    {
        var x = view.Q<Label>(id);
        if (x != null)
            x.text = text;
    }

    void Btn(string id, Action a, string text = null)
    {
        var x = view.Q<Button>(id);
        if (x == null)
            return;
        if (text != null)
            x.text = text;
        x.clicked += () =>
        {
            if (!busy)
                a();
        };
    }

    void Art(string id, Texture2D tex)
    {
        var x = view.Q(id);
        if (x != null && tex)
            x.style.backgroundImage = new StyleBackground(tex);
    }

    void Header()
    {
        root.Q<Label>("money").text = s.money.ToString();
        root.Q<Label>("footer-night").text = $"Ночь {s.night:00}";
        foreach (var n in new[] { "shift", "recipe", "alchemy", "inventory" })
            root.Q<Button>("nav-" + n).EnableInClassList("active",
                n == current
                || (n == "inventory" 
                    && Array.IndexOf(new[] { "missing", "goblin", "shift-result", "market", "cart", "purchase-success" }, current) >= 0)
                || (n == "recipe" && (current == "stamp" || current == "atlas"))
                || (n == "alchemy" && current == "result"));
        root.Q("header").style.display = current is "menu" or "slots" or "settings" or "credits" or "exit-confirm" or "pause"
            ? DisplayStyle.None : DisplayStyle.Flex;
        root.Q("navigation").style.display = current is "shift" or "recipe" or "alchemy" or "result"
            ? DisplayStyle.Flex : DisplayStyle.None;
    }

    void Go(string target)
    {
        if (busy)
            return;
        busy = true;
        holding = false;
        mixing?.Pause();
        view.AddToClassList("hidden-motion");
        view.SetEnabled(false);
        root.schedule.Execute(() =>
        {
            Show(target);
            view.AddToClassList("hidden-motion");
            view.SetEnabled(false);
            root.schedule.Execute(() =>
            {
                view.RemoveFromClassList("hidden-motion");
                root.schedule.Execute(() =>
                {
                    view.SetEnabled(true);
                    busy = false;
                    if (current == "shift" && s.stage == 0)
                        FocusName();
                }).StartingIn(250);
            }).StartingIn(40);
        }).StartingIn(240);
    }

    void OpenInventory()
    {
        if (busy || ModalOrClosed || current == "menu" || current == "inventory")
            return;
        inventoryBack = current;
        Go("inventory");
    }

    void Show(string target)
    {
        current = target;
        host.Clear();
        var asset = target switch
        {
            "menu" => mainMenu,
            "shift" => shift,
            "recipe" => recipe,
            "atlas" => atlas,
            "stamp" => stamp,
            "alchemy" => alchemy,
            "result" => result,
            "inventory" => inventory,
            _ => ExtraAsset(target) ?? shift
        };
        if (target == "slots")
        {
            var page = new VisualElement();
            page.AddToClassList("page");
            page.AddToClassList("slots");
            page.AddToClassList("outside");
            host.Add(page);
        }
        else
            asset.CloneTree(host);
        view = host.Q(className: "page");
        Header();
        if (target == "shift" || target == "recipe" || target == "shift-result" || target == "purchase-success")
            s.screen = target;
        switch (target)
        {

            case "menu":
                Btn("play", () => OpenSlots(true), "Новая игра →");
                Btn("resume", () => OpenSlots(false), "Сохранения");
                Btn("settings", () =>
                {
                    settingsBack = "menu";
                    Go("settings");
                });
                Btn("credits", () => Go("credits"));
                break;

            case "slots":
                ShowSlots();
                break;

            case "shift":
                SetupName();
                Text("heading",
                    s.stage == 0
                        ? "Добро пожаловать!"
                        : s.stage == 1
                        ? "Первая смена"
                        : $"Ночь {s.night:00} · дежурство");
                Text("sub", "22:00–06:00 · Ночная аптека");
                Text("shift-text",
                    s.stage == 0
                        ? ""
                        : s.stage == 1
                        ? "01  Изучите рецепт\n\n02  Проверьте разрешение\n\n03  Приготовьте и выдайте"
                        : $"09 посетителей ожидается\n\n{s.money} монет в кассе\n\nПечать: синяя · летучая мышь · {(s.night % 2 == 1 ? "две звезды" : "четыре звезды")}");
                view.Q("name-box").style.display = s.stage == 0 ? DisplayStyle.Flex : DisplayStyle.None;
                Btn("next", () =>
                {
                    if (s.stage == 0)
                    {
                        s.player = view.Q<TextField>("player-name").value.Trim();
                        if (s.player.Length == 0)
                        {
                            FocusName();
                            return;
                        }
                    }
                    s.stage = Math.Min(3, s.stage + 1);
                    if (s.stage == 1)
                        Save();
                    if (s.stage == 3)
                    {
                        s.screen = "recipe";
                        s.opening = s.money + s.urgent;
                        s.secondRoster = s.night % 2 == 0;
                        s.visitOrder = ShuffleVisits(s.secondRoster);
                        s.seals = RollSeals(s.night);
                        Save();
                    }
                    Go(s.stage == 3 ? "recipe" : "shift");
                }, s.stage == 0 ? "Начать историю →" : s.stage == 1 ? "Понятно, за работу →" : "Открыть аптеку →");
                Btn("stock", OpenInventory);
                break;

            case "recipe":
                ShowPatient();
                Btn("next",
                    () => Go(Damaged ? "atlas" : s.verified ? "alchemy" : "stamp"),
                    Damaged ? "Открыть атлас →" : s.verified ? "К приготовлению →" : "Проверить печать →");
                break;

            case "atlas":
                SetupAtlas();
                break;

            case "stamp":
                InspectSeal();
                break;

            case "alchemy":
                SetupAlchemy();
                break;

            case "result":
                ShowPatientResult();
                Text("payment", Fined ? $"Штраф: −{s.lastFine} монет"
                    : Fake ? "Касса без изменений"
                    : s.bad ? $"Возврат: {Math.Min(s.money, s.refundDue)} монет"
                    : s.lastRefund > 0 ? $"Оплата: +{s.lastPayment} · возврат: −{s.lastRefund}"
                    : $"К зачислению: +{s.lastPayment} монет");
                Btn("next", () =>
                {
                    if (s.bad)
                    {
                        Refund(s.refundDue);
                        s.refundDue = 0;
                        s.pending = false;
                        s.bad = false;
                        if (s.visitor >= 9)
                            FinishShift();
                        else
                        {
                            s.screen = "recipe";
                            Save();
                            Go("recipe");
                        }
                        return;
                    }
                    Advance();
                }, s.bad ? "Оформить возврат →" : "Следующий посетитель →");
                break;

            default:
                SetupExtra(target);
                break;
        }
    }

    void Advance()
    {
        s.visitor++;
        s.restored = false;
        s.lastFine = 0;
        s.hiddenIngredient = -1;
        if (s.visitor < VisitsPerNight && Damaged)
        {
            var candidates = new System.Collections.Generic.List<int>();
            for (int i = 0; i < Count; i++)
            {
                if (Need[i] > 0)
                    candidates.Add(i);
            }
            s.hiddenIngredient = candidates[UnityEngine.Random.Range(0, candidates.Count)];
        }
        s.verified = false;
        s.mixed = false;
        s.added = new int[Count];
        if (s.pending && s.visitor >= s.returnAt)
        {
            s.bad = true;
            Go("result");
            return;
        }
        if (s.visitor >= 9)
        {
            if (s.pending)
            {
                s.bad = true;
                Go("result");
            }
            else
                FinishShift();
        }
        else
        {
            s.screen = "recipe";
            Save();
            Go("recipe");
        }
    }

    void DrawPotionProgress(MeshGenerationContext context)
    {
        var rect = context.visualElement.contentRect;
        if (rect.height <= 6 || rect.width <= rect.height)
            return;

        var painter = context.painter2D;
        painter.lineCap = LineCap.Round;
        float left = rect.xMin + rect.height / 2;
        float length = rect.width - rect.height;

        void Stroke(Color32 color, float thickness, float fraction)
        {
            painter.strokeColor = color;
            painter.lineWidth = thickness;
            painter.BeginPath();
            painter.MoveTo(new Vector2(left, rect.center.y));
            painter.LineTo(new Vector2(left + length * fraction, rect.center.y));
            painter.Stroke();
        }

        Stroke(new Color32(230, 172, 80, 255), rect.height, 1);
        Stroke(new Color32(70, 36, 59, 255), rect.height - 6, 1);
        if (progress > 0)
            Stroke(new Color32(34, 178, 147, 255), rect.height - 6, progress / 100f);
    }

    void SetupAlchemy()
    {
        AddIcons();
        var meter = view.Q("progress");
        var percent = meter.Q<Label>("potion-percent");
        meter.generateVisualContent += DrawPotionProgress;

        void SetProgress(float value)
        {
            progress = Mathf.Clamp(value, 0, 100);
            percent.text = $"{progress:0}%";
            meter.MarkDirtyRepaint();
        }

        SetProgress(s.mixed ? 100 : 0);
        for (int i = 0; i < Count; i++)
        {
            int j = i;
            Btn("add-" + i, () =>
            {
                if (s.mixed || holding)
                    return;
                if (s.stock[j] <= 0)
                {
                    missing = j;
                    Go("missing");
                    return;
                }
                s.stock[j]--;
                s.added[j]++;
                RefreshAlchemy();
            });
        }
        Btn("reset", () =>
        {
            if (s.mixed || holding)
                return;
            for (int i = 0; i < Count; i++)
            {
                s.stock[i] += s.added[i];
                s.added[i] = 0;
            }
            SetProgress(0);
            RefreshAlchemy();
        });
        var mix = view.Q<Button>("mix");
        mix.RegisterCallback<PointerDownEvent>(e =>
        {
            if (busy || s.mixed || CheckMissing() || Array.TrueForAll(s.added, x => x == 0))
                return;
            holding = true;
            mix.CapturePointer(e.pointerId);
        }, TrickleDown.TrickleDown);
        mix.RegisterCallback<PointerUpEvent>(e =>
        {
            holding = false;
            if (mix.HasPointerCapture(e.pointerId))
                mix.ReleasePointer(e.pointerId);
        });
        mix.RegisterCallback<PointerCaptureOutEvent>(e => holding = false);
        mixing = view.schedule.Execute(() =>
        {
            if (!holding || s.mixed)
                return;
            SetProgress(progress + 2);
            if (progress >= 100)
            {
                s.mixed = true;
                holding = false;
                if (Fake)
                {
                    ApplyForgeryFine();
                    Go("result");
                    return;
                }
                RefreshAlchemy();
            }
        }).Every(40);
        Btn("give", () =>
        {
            if (!s.mixed || Fake)
                return;
            bool correct = true;
            for (int i = 0; i < Count; i++)
                correct &= s.added[i] == Need[i];
            s.lastPayment = Payment - s.advance;
            s.money += s.lastPayment;
            s.revenue += Payment;
            s.urgent += s.advance;
            s.advance = 0;
            s.lastRefund = 0;
            if (correct)
                s.successes++;
            else
            {
                s.errors++;
                if (!s.pending)
                {
                    s.pending = true;
                    s.returnAt = s.visitor + 2;
                    s.refundDue = Payment + 8;
                }
                else
                {
                    s.lastRefund = Refund(Payment + 8);
                }
            }
            Go("result");
        });
        Btn("back", () => Go("recipe"));
        RefreshAlchemy();
    }

    void ApplyForgeryFine()
    {
        // The clinic rejects the batch and collects any outstanding supply costs.
        int supplyCost = Math.Min(s.money, s.advance);
        s.money -= supplyCost;
        s.urgent += supplyCost;
        s.advance = 0;
        s.lastFine = Math.Min(s.money, ForgeryFine);
        s.money -= s.lastFine;
        s.fines += s.lastFine;
        s.errors++;
        s.lastRefund = s.lastPayment = 0;
        s.screen = "result";
        Save();
    }

    void RefreshAlchemy()
    {
        Text("heading", s.mixed ? "Готово!" : "В котле");
        Art("pot-art", Resources.Load<Texture2D>(s.mixed ? "Watercolor/vial" : "Watercolor/pot"));
        int row = 0;
        int extras = 0;
        for (int i = 0; i < Count; i++)
        {
            Text("stock-" + i, $"{names[i]} · {s.stock[i]}");
            view.Q<Button>("add-" + i).SetEnabled(!s.mixed);
            if (Need[i] > 0)
            {
                Art("dose-art-" + row, ItemArt(i));
                Text("dose-" + row, $"{names[i]}  {s.added[i]}/{Need[i]}");
                row++;
            }
            else
                extras += s.added[i];
        }
        Text("extra", extras > 0 ? $"Лишних ингредиентов: {extras}" : "");
        view.Q<Button>("reset").SetEnabled(!s.mixed);
        view.Q<Button>("mix").SetEnabled(!s.mixed);
        view.Q<Button>("give").SetEnabled(s.mixed);
    }
}
