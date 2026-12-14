using System;
using System.Collections.Generic;
using UnityEngine;

internal enum ResearchExperimentMode { Heat, Soak, Blend, Inspect }
internal enum ResearchMaterialReaction { Mushroom, Meat, Gel, Honey, Shell, Mineral, Egg }

[Serializable]
internal struct RecipeResearchProgress
{
    [Serializable]
    internal sealed class Observation
    {
        public int itemId;
        public int mask;
    }

    public int nightcapObservations;
    public int saltObservations;
    public int trials;
    public List<Observation> observations;
    public List<string> approvedRecipes;

    internal bool IsValid
    {
        get
        {
            if (nightcapObservations < 0 || nightcapObservations > 7 || saltObservations < 0 || saltObservations > 7 ||
                trials < 0 || trials > 7 ||
                ((trials & 1) != 0 && !HasEvidence(nightcapObservations, 0)) ||
                ((trials & 2) != 0 && !HasEvidence(nightcapObservations, 2)) ||
                ((trials & 4) != 0 && !HasEvidence(saltObservations, 0))) return false;

            if (observations != null)
            {
                if (observations.Count > 512) return false;
                var items = new HashSet<int>();
                foreach (var entry in observations)
                    if (entry == null || entry.itemId <= 0 || entry.mask < 1 || entry.mask > 7 ||
                        !items.Add(entry.itemId)) return false;
            }
            if (approvedRecipes == null) return true;
            if (approvedRecipes.Count > 512) return false;
            var recipes = new HashSet<string>();
            foreach (string id in approvedRecipes)
                if (string.IsNullOrWhiteSpace(id) || id.Length > 160 || !recipes.Add(id)) return false;
            return true;
        }
    }

    internal static bool HasEvidence(int observed, int needed) =>
        (observed & (1 << needed)) != 0 && (observed & (observed - 1)) != 0;

    internal int Read(int itemId)
    {
        int legacy = itemId == RecipeResearch.Nightcap ? nightcapObservations :
            itemId == RecipeResearch.Salt ? saltObservations : 0;
        return legacy | (observations?.Find(x => x.itemId == itemId)?.mask ?? 0);
    }

    internal void Record(int itemId, int test)
    {
        observations ??= new List<Observation>();
        var saved = observations.Find(x => x.itemId == itemId);
        if (saved == null)
        {
            saved = new Observation { itemId = itemId };
            observations.Add(saved);
        }
        saved.mask |= 1 << test;
    }

    internal bool IsApproved(string id) => (trials & RecipeResearch.LegacyTrialBit(id)) != 0 ||
        (approvedRecipes?.Contains(id) ?? false);

    internal void Approve(string id)
    {
        if (IsApproved(id)) return;
        approvedRecipes ??= new List<string>();
        approvedRecipes.Add(id);
    }
}

internal static class RecipeResearch
{
    internal const int Nightcap = 3000;
    internal const int Salt = 3032;
    internal const string Grilled = "monster_nightcap_grilled";
    private const string Soup = "monster_nightcap_soup";
    private const string SaltPotato = "monster_rock_salt_potato";

    internal sealed class Test
    {
        internal readonly ResearchExperimentMode Mode;
        internal readonly string Name, Result;
        internal readonly float Minimum, Maximum;
        internal Test(ResearchExperimentMode mode, string name, string result, float minimum = .50f, float maximum = .76f)
        {
            Mode = mode;
            Name = name;
            Result = result;
            Minimum = minimum;
            Maximum = maximum;
        }
    }

    private static EncyclopediaMonsterCatalog catalog;
    private static EncyclopediaMonsterCatalog Catalog =>
        catalog ??= Resources.Load<EncyclopediaMonsterCatalog>("TavernUI/Bestiary/MonsterCatalog");

    internal static IReadOnlyList<Item> Specimens => Catalog != null ? Catalog.MonsterIngredients : Array.Empty<Item>();
    internal static bool Includes(Item item) => item != null && Catalog != null && Catalog.IsMonsterIngredient(item);
    internal static bool HasSpecimen(Item item, InventoryManager inventory) => item != null && inventory != null &&
        (inventory.ItemHolder?.HeldItem == item || inventory.items.Exists(slot => slot?.item == item && slot.count > 0));

    private static readonly Dictionary<int, Test[]> Profiles = new Dictionary<int, Test[]>
    {
        [3000] = new[]
        {
            new Test(ResearchExperimentMode.Heat, "약한 열", "푸른 빛이 가라앉고 고소한 향이 올라온다.", 0.47f, 0.64f),
            new Test(ResearchExperimentMode.Heat, "센 열", "가장자리가 금세 타고 향이 사라진다.", 0.76f, 0.92f),
            new Test(ResearchExperimentMode.Soak, "물", "향이 물에 퍼지고 속살이 부드러워진다.", 0.54f, 0.79f)
        },
        [3032] = new[]
        {
            new Test(ResearchExperimentMode.Blend, "감자", "감자가 짠맛을 받아들이고 구수한 향이 살아난다."),
            new Test(ResearchExperimentMode.Blend, "베리", "베리의 새콤한 향이 짠맛에 묻힌다."),
            new Test(ResearchExperimentMode.Blend, "잎채소", "잎에서 물이 나오면서 맛이 엷어진다.")
        },
        [3004] = new[]
        {
            new Test(ResearchExperimentMode.Inspect, "껍질과 속살", "단단한 막 안쪽의 연한 살을 결대로 분리할 수 있다."),
            new Test(ResearchExperimentMode.Heat, "겉면 가열", "겉은 바삭해지고 속의 육즙은 남는다.", 0.66f, 0.84f),
            new Test(ResearchExperimentMode.Soak, "따뜻한 물", "마수살의 깊은 맛이 국물에 우러난다.", 0.57f, 0.8f)
        },
        [3008] = new[]
        {
            new Test(ResearchExperimentMode.Inspect, "힘줄의 결", "결을 가로질러 손질하면 질긴 가닥이 짧아진다."),
            new Test(ResearchExperimentMode.Heat, "빠른 가열", "짧게 센 열을 주면 힘줄 표면이 노릇해진다.", 0.64f, 0.83f),
            new Test(ResearchExperimentMode.Soak, "물에 담그기", "오래 담가야 결이 느슨해지고 향도 조금 옅어진다.", 0.63f, 0.84f)
        },
        [3012] = new[]
        {
            new Test(ResearchExperimentMode.Inspect, "등심 단면", "고운 결 사이의 지방이 육즙을 붙잡는다."),
            new Test(ResearchExperimentMode.Heat, "등심 겉면", "센 열에서 겉에 진한 갈색 껍질이 생긴다.", 0.69f, 0.87f),
            new Test(ResearchExperimentMode.Soak, "육즙 확인", "물기가 많으면 겉면이 쉽게 노릇해지지 않는다.", 0.43f, 0.65f)
        },
        [3016] = new[]
        {
            new Test(ResearchExperimentMode.Inspect, "젤리막", "얇은 막이 속의 맑은 젤을 형태 그대로 감싼다."),
            new Test(ResearchExperimentMode.Heat, "젤리핵 가열", "짧게 데우면 겉이 쫀득해지고 오래 데우면 녹는다.", 0.48f, 0.68f),
            new Test(ResearchExperimentMode.Soak, "젤리핵 우림", "따뜻한 물에서 속이 풀리며 국물에 농도가 생긴다.", 0.58f, 0.83f)
        },
        [3019] = new[]
        {
            new Test(ResearchExperimentMode.Inspect, "집게살 단면", "껍질 경계 아래 한 덩어리로 떼어낼 수 있는 살이 보인다."),
            new Test(ResearchExperimentMode.Heat, "집게살 가열", "열이 닿은 쪽부터 살이 희어지고 단단해진다.", 0.51f, 0.7f),
            new Test(ResearchExperimentMode.Soak, "집게살 우리기", "감칠맛이 물로 퍼지면서 살의 단맛이 남는다.", 0.58f, 0.82f)
        },
        [3023] = new[]
        {
            new Test(ResearchExperimentMode.Inspect, "알의 막", "얇은 막 안쪽에 황금빛이 도는 노른자가 있다."),
            new Test(ResearchExperimentMode.Heat, "알 가열", "짧게 데우면 가장자리가 먼저 익고 가운데는 부드럽다.", 0.56f, 0.75f),
            new Test(ResearchExperimentMode.Soak, "알 중탕", "완만한 열에서 알이 매끄럽고 고르게 굳는다.", 0.55f, 0.79f)
        },
        [3026] = new[]
        {
            new Test(ResearchExperimentMode.Inspect, "꿀의 점도", "맑은 층이 천천히 흐르고 꽃 향이 오래 남는다."),
            new Test(ResearchExperimentMode.Heat, "꿀 조림", "약한 열에서 달콤한 향과 윤기가 또렷해진다.", 0.43f, 0.63f),
            new Test(ResearchExperimentMode.Blend, "사과", "사과의 산미가 꿀의 단맛을 가볍게 해 준다.")
        },
        [3030] = new[]
        {
            new Test(ResearchExperimentMode.Inspect, "꼬리살 결", "단단한 껍질 안쪽에 익혀도 형태가 남는 살이 있다."),
            new Test(ResearchExperimentMode.Heat, "꼬리살 가열", "센 열에서 표면이 빠르게 마르고 살의 향이 올라온다.", 0.67f, 0.86f),
            new Test(ResearchExperimentMode.Blend, "채소", "채소의 수분이 꼬리살의 진한 향을 부드럽게 한다.")
        },
        [3034] = new[]
        {
            new Test(ResearchExperimentMode.Inspect, "청갓 단면", "푸른 가장자리 아래 밝고 고운 층이 보인다."),
            new Test(ResearchExperimentMode.Heat, "청갓 가열", "센 열에서 색이 빠르게 탁해지고 향이 엷어진다.", 0.61f, 0.8f),
            new Test(ResearchExperimentMode.Soak, "청갓 우림", "물에 은은한 향이 퍼져 국물 재료와 잘 어울린다.", 0.49f, 0.75f)
        },
        [3036] = new[]
        {
            new Test(ResearchExperimentMode.Inspect, "포자 크림 결", "가벼운 층 아래 걸쭉한 크림이 모여 있다."),
            new Test(ResearchExperimentMode.Heat, "크림 가열", "부드럽게 가열하면 크림이 풀리고 향이 진해진다.", 0.45f, 0.65f),
            new Test(ResearchExperimentMode.Blend, "빵", "빵의 결 사이에 크림이 스미고 고소한 향이 남는다.")
        },
        [3038] = new[]
        {
            new Test(ResearchExperimentMode.Inspect, "밀랍 단면", "옅은 층과 짙은 층이 겹쳐 있고 밝은 층에서 향이 난다."),
            new Test(ResearchExperimentMode.Heat, "밀랍 녹이기", "완만한 열에서 가장자리부터 녹아 얇게 퍼진다.", 0.46f, 0.66f),
            new Test(ResearchExperimentMode.Blend, "사과", "얇은 밀랍 층이 사과의 즙을 감싸 향을 남긴다.")
        },
        [3040] = new[]
        {
            new Test(ResearchExperimentMode.Inspect, "젤 응집 확인", "동그랗게 뭉친 층 안쪽에 달콤한 액이 고여 있다."),
            new Test(ResearchExperimentMode.Soak, "젤 풀기", "따뜻한 물에서 천천히 풀려 걸쭉해진다.", 0.56f, 0.79f),
            new Test(ResearchExperimentMode.Blend, "베리", "베리의 산미가 젤의 진한 단맛을 잡아 줘 잼에 어울린다.")
        },
        [3005] = new[]
        {
            new Test(ResearchExperimentMode.Inspect, "손질면", "단단한 막이 벗겨져 살이 고르게 드러난다."),
            new Test(ResearchExperimentMode.Heat, "가열 확인", "손질면이 넓어져 열이 고르게 닿는다.", 0.58f, 0.78f),
            new Test(ResearchExperimentMode.Soak, "물 반응", "손질 전보다 맛이 빠르게 우러난다.", 0.44f, 0.71f)
        },
        [3013] = new[]
        {
            new Test(ResearchExperimentMode.Inspect, "등심 결 정리", "잘라낸 가장자리에 남은 지방층이 보인다."),
            new Test(ResearchExperimentMode.Heat, "손질면 가열", "고른 두께 덕분에 표면색이 일정하게 바뀐다.", 0.62f, 0.81f),
            new Test(ResearchExperimentMode.Soak, "수분 확인", "표면에 물기가 오래 남으므로 굽기 전에 닦아 내기 좋다.", 0.41f, 0.62f)
        },
        [3001] = new[]
        {
            new Test(ResearchExperimentMode.Inspect, "버섯 손질면", "손질면이 넓어져 안쪽의 부드러운 층이 드러난다."),
            new Test(ResearchExperimentMode.Heat, "손질면 가열", "잘린 가장자리에서 향이 먼저 올라온다.", 0.45f, 0.66f),
            new Test(ResearchExperimentMode.Soak, "손질 버섯 우림", "자른 면에서 향이 빨리 퍼져 국물이 짙어진다.", 0.46f, 0.73f)
        },
        [3009] = new[]
        {
            new Test(ResearchExperimentMode.Inspect, "짧아진 결", "잘라낸 힘줄의 가닥이 작은 묶음으로 풀려 있다."),
            new Test(ResearchExperimentMode.Heat, "힘줄 굽기", "작은 묶음은 센 열에도 속까지 빠르게 익는다.", 0.6f, 0.79f),
            new Test(ResearchExperimentMode.Soak, "결 풀기", "손질 전보다 빠르게 부드러워진다.", 0.47f, 0.72f)
        },
        [3020] = new[]
        {
            new Test(ResearchExperimentMode.Inspect, "껍질 제거면", "껍질과 살이 깔끔하게 분리되어 있다."),
            new Test(ResearchExperimentMode.Heat, "집게살 재가열", "얇은 부분부터 희게 익는다.", 0.53f, 0.73f),
            new Test(ResearchExperimentMode.Soak, "집게살 우림", "껍질이 없는 만큼 국물에 감칠맛이 빠르게 난다.", 0.45f, 0.7f)
        },
        [3042] = new[]
        {
            new Test(ResearchExperimentMode.Inspect, "발광 관찰", "포자 안에 푸른 빛이 맺힌다."),
            new Test(ResearchExperimentMode.Soak, "수증기", "따뜻한 김을 쐬면 버섯 향이 진해진다."),
            new Test(ResearchExperimentMode.Blend, "청갓 버섯", "갓 안쪽에 포자가 고르게 달라붙는다.")
        },
        [3043] = new[]
        {
            new Test(ResearchExperimentMode.Inspect, "갑각 단면", "두꺼운 층이 겹쳐 충격을 흡수한다."),
            new Test(ResearchExperimentMode.Heat, "내열 검사", "가열하면 가장자리부터 유연해진다."),
            new Test(ResearchExperimentMode.Soak, "담금질", "식히면 더 단단해져 사냥 장비 강화에 적합하다.")
        },
        [3044] = new[]
        {
            new Test(ResearchExperimentMode.Blend, "우유", "꽃향기가 우유에 부드럽게 퍼진다."),
            new Test(ResearchExperimentMode.Heat, "약한 열", "젤리가 천천히 걸쭉해진다."),
            new Test(ResearchExperimentMode.Inspect, "결정 관찰", "작은 황금빛 결정이 섞여 있다.")
        },
        [3100] = new[]
        {
            new Test(ResearchExperimentMode.Inspect, "가죽 결", "촘촘한 결은 잡아당겨도 형태가 쉽게 흐트러지지 않는다."),
            new Test(ResearchExperimentMode.Heat, "열 내구", "약한 열에서 표면이 마르고 탄력이 조금 줄어든다.", 0.39f, 0.6f),
            new Test(ResearchExperimentMode.Soak, "흡수성", "물이 표면에 맺힌 뒤 안쪽으로 천천히 스민다.", 0.52f, 0.76f)
        },
        [3101] = new[]
        {
            new Test(ResearchExperimentMode.Inspect, "등껍질 단면", "겹으로 쌓인 층이 두껍고 가운데가 단단하다."),
            new Test(ResearchExperimentMode.Heat, "등껍질 가열", "표면 온도는 올라가지만 안쪽은 서서히 데워진다.", 0.59f, 0.8f),
            new Test(ResearchExperimentMode.Soak, "등껍질 방수", "물이 겉에 맺히고 잘 스며들지 않는다.", 0.51f, 0.75f)
        },
        [3102] = new[]
        {
            new Test(ResearchExperimentMode.Inspect, "비늘 겹침", "얇고 단단한 조각들이 서로 겹쳐 이어진다."),
            new Test(ResearchExperimentMode.Heat, "센 열 내구", "센 열에서도 비늘의 색과 모양이 거의 그대로다.", 0.73f, 0.91f),
            new Test(ResearchExperimentMode.Soak, "식힌 비늘", "물에 담그면 온도가 떨어져도 뒤틀리지 않는다.", 0.5f, 0.76f)
        },
        [3103] = new[]
        {
            new Test(ResearchExperimentMode.Inspect, "송곳니 단면", "단단한 겉층 아래 높게 밀집된 중심부가 보인다."),
            new Test(ResearchExperimentMode.Heat, "송곳니 내열", "끝부터 온도가 오르며 길게 가열하면 가는 결이 드러난다.", 0.59f, 0.8f),
            new Test(ResearchExperimentMode.Soak, "표면 관찰", "물이 끝을 따라 흐르고 갈라진 틈에 잠시 고인다.", 0.48f, 0.73f)
        }
    };

    private static readonly Test[] StandardTests =
    {
        new Test(ResearchExperimentMode.Inspect, "단면 관찰", "표면과 안쪽의 결을 비교해 기록했다."),
        new Test(ResearchExperimentMode.Heat, "가열 반응", "열이 닿을 때 생기는 변화를 기록했다."),
        new Test(ResearchExperimentMode.Soak, "물 반응", "수분에 닿을 때 생기는 변화를 기록했다.")
    };

    internal static Test[] Tests(Item item) => item != null && Profiles.TryGetValue(item.itemId, out var tests) ? tests : StandardTests;
    internal static int LegacyTrialBit(string id) => id switch { Grilled => 1, Soup => 2, SaltPotato => 4, _ => 0 };

    internal static int RequiredTest(Item specimen, CookingRecipe recipe)
    {
        if (recipe.RecipeId == Grilled || recipe.RecipeId == SaltPotato) return 0;
        if (recipe.RecipeId == Soup || recipe.RecipeId == "foodpack_greensalad") return 2;
        var steps = recipe.Steps;
        var process = steps.Length > 0 && steps[steps.Length - 1] != null ? steps[steps.Length - 1].ProcessType : ItemProcessType.Slice;
        var tests = Tests(specimen);
        if (recipe.Ingredients.Length > 1)
            for (int i = 0; i < tests.Length; i++) if (tests[i].Mode == ResearchExperimentMode.Blend) return i;

        var preferred = process == ItemProcessType.Boil ? ResearchExperimentMode.Soak :
            process == ItemProcessType.Slice ? ResearchExperimentMode.Inspect : ResearchExperimentMode.Heat;
        for (int i = 0; i < tests.Length; i++) if (tests[i].Mode == preferred) return i;
        return 0;
    }

    internal static ResearchMaterialReaction Reaction(Item item) => item.itemId switch
    {
        3000 or 3001 or 3034 or 3036 or 3042 => ResearchMaterialReaction.Mushroom,
        3004 or 3005 or 3008 or 3009 or 3012 or 3013 => ResearchMaterialReaction.Meat,
        3016 or 3040 => ResearchMaterialReaction.Gel,
        3026 or 3038 or 3044 => ResearchMaterialReaction.Honey,
        3019 or 3020 or 3030 or 3100 or 3101 or 3102 or 3103 or 3043 => ResearchMaterialReaction.Shell,
        3023 => ResearchMaterialReaction.Egg,
        _ => ResearchMaterialReaction.Mineral
    };

    internal static string HeatResponse(ResearchMaterialReaction reaction) => reaction switch
    {
        ResearchMaterialReaction.Mushroom => "갓에 밝은 빛이 맺히고 향이 올라와요.",
        ResearchMaterialReaction.Meat => "겉면이 익으면서 옅은 김이 올라와요.",
        ResearchMaterialReaction.Gel => "젤이 부드러워지며 안쪽에 기포가 생겨요.",
        ResearchMaterialReaction.Honey => "시료가 부드럽게 풀리고 윤기가 돌아요.",
        ResearchMaterialReaction.Shell => "표면의 수분이 줄고 결이 드러나요.",
        ResearchMaterialReaction.Egg => "가장자리가 익으며 색이 밝아져요.",
        _ => "따뜻해진 표면의 작은 알갱이가 드러나요."
    };

    internal static string HeatFailure(ResearchMaterialReaction reaction) => reaction switch
    {
        ResearchMaterialReaction.Mushroom => "갓 가장자리부터 그을려요. 불을 놓아 식힌 뒤 짧게 다시 눌러 보세요.",
        ResearchMaterialReaction.Meat => "겉면의 수분이 너무 빨리 날아가요. 불을 놓고 초록 구간까지 식히세요.",
        ResearchMaterialReaction.Gel => "젤이 풀어지기 시작해요. 불을 놓아 식힌 뒤 짧게 다시 눌러 보세요.",
        ResearchMaterialReaction.Honey => "시료의 색이 짙어져요. 불을 놓아 식힌 뒤 약한 열을 유지하세요.",
        _ => "목표 온도를 넘겼어요. 불을 놓고 초록 구간까지 식히세요."
    };

    internal static string SoakFailure(ResearchMaterialReaction reaction, bool late)
    {
        if (late) return reaction == ResearchMaterialReaction.Mushroom
            ? "버섯 향이 물로 너무 많이 빠졌어요. 다음엔 초록 구간 초입에서 꺼내세요."
            : "반응이 너무 오래 이어졌어요. 다음엔 초록 구간 초입에서 꺼내세요.";
        return reaction switch
        {
            ResearchMaterialReaction.Meat => "겉만 부드러워졌어요. 다시 담가 물결이 밝아질 때까지 기다리세요.",
            ResearchMaterialReaction.Mushroom => "버섯 향이 아직 물에 퍼지지 않았어요. 초록 구간까지 기다리세요.",
            ResearchMaterialReaction.Shell => "물이 겉에만 맺혔어요. 다음엔 바늘이 초록 구간에 닿을 때 꺼내세요.",
            _ => "아직 반응이 약해요. 다시 담갔다가 바늘이 초록 구간에 닿으면 꺼내세요."
        };
    }

    internal static string CookingClue(Item specimen, CookingRecipe recipe)
    {
        return recipe.RecipeId switch
        {
            Grilled => "화로 · 약한 열에서 버섯 향을 살려요.",
            Soup => "냄비 · 버섯 향을 국물에 우려요.",
            SaltPotato => "감자와 배합 · 소금의 짠맛을 살려요.",
            _ => Tests(specimen)[RequiredTest(specimen, recipe)].Result
        };
    }

    internal static string TrialKitchenHint(CookingRecipe recipe)
    {
        if (recipe.RecipeId == Grilled)
            return "밤빛 버섯을 들고 화로에 올린 뒤 표시 구간에서 꺼내세요.";
        var steps = recipe.Steps;
        if (steps.Length == 0 || steps[0]?.InputItem == null) return "";
        return steps[0].InputItem.itemName + " · " + ToolName(steps[0].ProcessType) + "에서 시작";
    }

    internal static string DirectionName(CookingRecipe recipe) => recipe.RecipeId switch
    {
        Grilled => "고소한 향을 살린다",
        Soup => "향을 국물에 우린다",
        SaltPotato => "감자에 짠맛을 더한다",
        _ => recipe.DisplayName
    };

    internal static string ToolName(ItemProcessType process) => process switch
    {
        ItemProcessType.Slice => "도마",
        ItemProcessType.Stove => "화로",
        _ => RecipeBookUI.GetProcessName(process)
    };
}

public partial class RecipeBookManager
{
    private RecipeResearchProgress research;

    internal bool IsResearchRecipe(CookingRecipe recipe) => CookingStationIndicator.UseWorldControls && IsListedRecipe(recipe) &&
        Array.Exists(recipe.Ingredients, part => RecipeResearch.Includes(part?.Item));

    internal bool RequiresResearch(CookingRecipe recipe) => IsResearchRecipe(recipe) &&
        (GameplayTestSettings.UsesRestaurantProgression || RecipeResearch.LegacyTrialBit(recipe.RecipeId) != 0);
    internal bool IsTrialRecipe(CookingRecipe recipe) => !GameplayTestSettings.UsesRestaurantProgression &&
        IsResearchRecipe(recipe) && !IsUnlocked(recipe) && research.IsApproved(recipe.RecipeId);

    internal int ResearchObservations(Item specimen) => specimen != null ? research.Read(specimen.itemId) : 0;

    internal bool IsMaterialResearched(Item specimen)
    {
        int mask = ResearchObservations(specimen);
        return mask != 0 && (mask & (mask - 1)) != 0;
    }

    // The bluecap is a secondary ingredient. Only studying the boss spore reveals its dish.
    private static bool CanRevealWith(CookingRecipe recipe, Item specimen) =>
        specimen != null && (recipe.ResultItem?.itemId != 3045 || specimen.itemId == 3042);

    internal bool HasResearchedIngredient(CookingRecipe recipe) => recipe != null &&
        Array.Exists(recipe.Ingredients, part => part?.Item != null &&
            CanRevealWith(recipe, part.Item) && RecipeResearch.Includes(part.Item) && IsMaterialResearched(part.Item));

    internal bool RecordResearchObservation(Item specimen, int test, InventoryManager inventory)
    {
        if (!CookingStationIndicator.UseWorldControls || !RecipeResearch.Includes(specimen) ||
            !RecipeResearch.HasSpecimen(specimen, inventory) || test < 0 || test >= RecipeResearch.Tests(specimen).Length) return false;
        if (GameplayTestSettings.UsesRestaurantProgression && IsMaterialResearched(specimen)) return false;
        if (GameplayTestSettings.UsesRestaurantProgression && (ResearchObservations(specimen) & (1 << test)) != 0) return false;
        research.Record(specimen.itemId, test);
        if (GameplayTestSettings.UsesRestaurantProgression && IsMaterialResearched(specimen))
            foreach (var recipe in ResearchRecipes(specimen)) UnlockRecipe(recipe);
        if (saveAutomatically) Save();
        RecipeBookChanged?.Invoke();
        return true;
    }

    internal IEnumerable<CookingRecipe> ResearchRecipes(Item specimen)
    {
        if (recipeDatabase == null || specimen == null) yield break;
        foreach (var recipe in recipeDatabase.Recipes)
            if (recipe != null && recipe.IsValid && IsListedRecipe(recipe) && CanRevealWith(recipe, specimen) &&
                Array.Exists(recipe.Ingredients, part => part?.Item == specimen))
                yield return recipe;
    }

    internal bool TryApproveTrial(Item specimen, CookingRecipe recipe, out string message)
    {
        if (GameplayTestSettings.UsesRestaurantProgression)
        {
            message = "재료의 서로 다른 관찰 두 가지를 마치면 관련 요리가 모두 해금돼요.";
            if (!IsUnlocked(recipe)) return false;
            TrackRecipe(recipe);
            message = "재료 연구 완료 · 이 요리를 추적합니다.";
            return true;
        }
        message = "이 시료와 연결된 요리를 선택하세요.";
        if (!IsResearchRecipe(recipe) || !RecipeResearch.Includes(specimen) ||
            !Array.Exists(recipe.Ingredients, part => part?.Item == specimen)) return false;
        if (IsUnlocked(recipe))
        {
            message = "이미 레시피북에 기록한 요리예요.";
            return false;
        }
        int test = RecipeResearch.RequiredTest(specimen, recipe);
        if (!RecipeResearchProgress.HasEvidence(ResearchObservations(specimen), test))
        {
            message = $"‘{RecipeResearch.Tests(specimen)[test].Name}’을 포함해 결과 두 가지를 비교하세요.";
            return false;
        }

        research.Approve(recipe.RecipeId);
        TrackRecipe(recipe);
        if (saveAutomatically) Save();
        RecipeBookChanged?.Invoke();
        message = "시험 조리가 열렸어요. 주방에서 완성하고 결과를 가져오세요.";
        return true;
    }
}
