using System;
using UnityEngine;
using UnityEngine.UIElements;

public partial class MonstroGame
{
    const int VisitsPerNight = 9;

    sealed class PatientCase
    {
        public readonly string Portrait;
        public readonly string Diagnosis;
        public readonly string Complaint;
        public readonly string Recovery;
        public readonly int[] Ingredients;

        public PatientCase(string portrait, string diagnosis, string complaint, string recovery,
            params int[] ingredients)
        {
            Portrait = portrait;
            Diagnosis = diagnosis;
            Complaint = complaint;
            Recovery = recovery;
            Ingredients = ingredients;
        }
    }

    static readonly string[] PatientNames = { "Моти", "Искра", "Капля", "Шурш" };
    static readonly string[] Professions =
    {
        "Ночной курьер", "Дракончик-почтальон", "Слизень-библиотекарь", "Кот-фонарщик"
    };
    static readonly string[] HealthyPortraits = { "moti_well", "iskra_well", "kaplya_well", "shursh_well" };

    // Each group of four follows the same patient order. Doses follow the shelf order.
    static readonly PatientCase[] Cases =
    {
        new PatientCase("moti_01", "Лунное головокружение",
            "Луна одна, а я вижу три. И каждая крутится в свою сторону!",
            "Улица больше не кружится. Успею доставить последнюю посылку!",
            1, 2, 1, 0, 0, 0, 0, 0, 0, 0),
        new PatientCase("iskra_01", "Огненная икота",
            "Ик! Уже два письма сгорели прямо в сумке.",
            "Икота прошла! Теперь за письма можно не бояться.",
            0, 0, 0, 1, 0, 1, 2, 0, 0, 0),
        new PatientCase("kaplya_01", "Ростковая лихорадка",
            "С утра на макушке целая грядка. Листья щекочут мне очки.",
            "Наконец-то можно читать, не выглядывая из кустов!",
            0, 1, 0, 0, 1, 0, 0, 1, 0, 0),
        new PatientCase("shursh_01", "Грозовая шерсть",
            "Только трону фонарь, как от усов летят искры!",
            "Погладил усы и ни одной искры. Красота!",
            0, 0, 0, 0, 0, 1, 0, 0, 2, 1),

        new PatientCase("moti_02", "Шляпочная сыпь",
            "Вчера был один гриб, а сегодня уже три. Капюшон не налезает!",
            "Грибы исчезли! Капюшон снова впору.",
            1, 0, 0, 0, 2, 0, 1, 0, 0, 0),
        new PatientCase("iskra_02", "Синяя крапинка",
            "Синие точки на щеках чешутся, особенно когда взлетаю.",
            "Щёки больше не чешутся. Полечу разносить почту!",
            0, 0, 1, 0, 0, 0, 0, 1, 0, 2),
        new PatientCase("kaplya_02", "Пузырьковый звон",
            "В голове лопаются пузырьки. В читальном зале все оборачиваются.",
            "Какая тишина! Снова слышно, как шелестят страницы.",
            0, 2, 0, 1, 0, 0, 0, 0, 1, 0),
        new PatientCase("shursh_02", "Снежные ушки",
            "С ушей свисают сосульки. Звенят на каждом шагу.",
            "Уши оттаяли! Даже мышь на соседней крыше слышу.",
            0, 0, 1, 0, 0, 1, 0, 1, 0, 0),

        new PatientCase("moti_03", "Иней на рожках",
            "Рожки обледенели. Талая вода капает прямо в наушники.",
            "Рожки тёплые, наушники сухие. Спасибо!",
            1, 0, 0, 1, 0, 0, 1, 0, 0, 0),
        new PatientCase("iskra_03", "Драконья бессонница",
            "Третью ночь не сплю. Сегодня чуть не уснул на лету.",
            "Наконец-то хочется свернуться клубочком и спокойно уснуть.",
            0, 0, 1, 1, 0, 0, 0, 0, 0, 1),
        new PatientCase("kaplya_03", "Текучая слабость",
            "Растекаюсь по столу. Ещё немного, и промокнет весь каталог!",
            "Снова держу форму! Теперь книги в безопасности.",
            1, 0, 0, 0, 0, 1, 0, 1, 0, 0),
        new PatientCase("shursh_03", "Фонарный насморк",
            "Нос светится ярче фонаря. Апчхи! Платки уже кончились.",
            "Нос больше не светится. И чихать перестал!",
            0, 0, 0, 0, 0, 1, 1, 0, 2, 0)
    };

    // Both rotations use exactly one full opening stock before any refusals.
    static readonly int[] FirstRoster = { 0, 1, 2, 3, 4, 5, 6, 7, 8 };
    static readonly int[] SecondRoster = { 2, 1, 0, 11, 4, 9, 6, 5, 10 };

    static int[] ShuffleVisits(bool secondRoster)
    {
        var order = (int[])(secondRoster ? SecondRoster : FirstRoster).Clone();
        int patients = PatientNames.Length;
        do
        {
            for (int i = order.Length - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                (order[i], order[j]) = (order[j], order[i]);
            }
        }
        while (HasConsecutiveVisits(order, patients));
        return order;
    }

    static bool HasConsecutiveVisits(int[] order, int patients)
    {
        for (int i = 1; i < order.Length; i++)
        {
            if (order[i] % patients == order[i - 1] % patients)
                return true;
        }
        return false;
    }

    int CaseAt(int visit)
    {
        // Keep the original sequence for saves made before random queues.
        var roster = s.visitOrder;
        if (roster == null || roster.Length != VisitsPerNight)
            roster = s.secondRoster ? SecondRoster : FirstRoster;
        return roster[Math.Clamp(visit, 0, roster.Length - 1)];
    }

    int[] Need => Cases[CaseAt(s.visitor)].Ingredients;

    // Older saves always hid night dew when the prescription was damaged.
    int HiddenIngredient => s.hiddenIngredient >= 0 && s.hiddenIngredient < Count && Need[s.hiddenIngredient] > 0
        ? s.hiddenIngredient
        : Need[1] > 0 ? 1 : Array.FindIndex(Need, amount => amount > 0);

    void ShowPortrait(int id, bool recovered)
    {
        string sprite = recovered ? HealthyPortraits[id % PatientNames.Length] : Cases[id].Portrait;
        Art("patient-art", Resources.Load<Texture2D>("Watercolor/" + sprite));
    }

    void ShowPatient()
    {
        int id = CaseAt(s.visitor);
        int patient = id % PatientNames.Length;
        var illness = Cases[id];
        ShowPortrait(id, false);
        Text("heading", illness.Diagnosis);
        string kind = Damaged ? "Повреждённый рецепт" : s.verified ? "Печать принята" : "Требуется проверка печати";
        Text("sub", $"Посетитель {s.visitor + 1:00} из {VisitsPerNight:00}  ·  {kind}");
        Text("patient", $"{PatientNames[patient]} · {Professions[patient]}");
        Text("dialog", illness.Complaint);
        Text("recipe-title", $"Рецепт № {14 + s.visitor:000}");
        ShowPrescription();
        Btn("ask", () =>
        {
            int ingredient = Damaged ? HiddenIngredient : Array.FindIndex(illness.Ingredients, amount => amount > 0);
            Text("dialog", Damaged
                ? $"Помню, что было в размытой строке: {names[ingredient]} ×{illness.Ingredients[ingredient]}."
                : $"Запомнил одну строчку: {names[ingredient]} ×{illness.Ingredients[ingredient]}. Остальное есть на листке.");
        });
    }

    void ShowPatientResult()
    {
        // A delayed refund belongs to the order placed two visits before returnAt.
        int id = CaseAt(s.bad ? s.returnAt - 2 : s.visitor);
        string name = PatientNames[id % PatientNames.Length];
        var illness = Cases[id];
        bool wrongOrder = s.pending && s.returnAt == s.visitor + 2;
        bool recovered = !s.bad && !Fake && !wrongOrder && s.lastRefund == 0;
        ShowPortrait(id, recovered);
        Text("patient", name);

        if (s.bad || s.lastRefund > 0 && !Fake)
        {
            Text("heading", "Лекарство не помогло");
            Text("dialog", s.bad ? "Мне всё ещё плохо. Верните, пожалуйста, деньги." : "Спасибо, что вернули деньги.");
        }
        else if (Fined)
        {
            Text("heading", "Штраф за подделку");
            Text("dialog", "Клиника обнаружила дефект печати. Выдача лекарства отменена, оплата не поступит.");
            view.Q("payment").AddToClassList("danger");
        }
        else if (Fake)
        {
            Text("heading", "Отказ в выдаче");
            Text("dialog", "Понятно. Вернусь в клинику за новым рецептом.");
        }
        else if (wrongOrder)
        {
            Text("heading", "Лекарство получено");
            Text("dialog", "Попробую лекарство дома. Спасибо!");
        }
        else
        {
            Text("heading", "Лечение помогло");
            Text("dialog", illness.Recovery);
        }
    }
}
