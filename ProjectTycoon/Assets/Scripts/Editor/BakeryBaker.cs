using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEditor;
using TMPro;
using ZooTycoon.Core;
using ZooTycoon.World;

namespace ZooTycoon.Editor
{
    // 설계 08 v0.5 · 굴 격자 설계 v0.5 · 손님 동선 설계 v0.2: 빵집 프리팹을 통째로 다시 만든다. 사물 자리 숫자는 Core BakeryLayout과 같은 값을 쓴다.
    // 사물 프리팹(진열대·오븐·계산대) + 표시(파기 태그·빈 자리) + 똥 + Shop(BakeryView·손님 스포너·흙 배경·굴 그림·입구 아치) + VisitorView.
    // 설계 25: 밭(Plot) + 농장(Farm: 굴 그림·구멍 아치·웜뱃), 광장 농장 문.
    // 스프라이트는 한 칸 2px·PPU 80(Sprites/World/Shop, Resources/Sprites/Shop/Breads, 원본 Shop/Source~). 굴 그림 재료(타일·빈 자리)는 한 칸 1px·PPU 40
    public static class BakeryBaker
    {
        const string k_SpriteDir = "Assets/Sprites/World/Shop/";
        const string k_BreadDir = "Assets/Resources/Sprites/Shop/Breads/";
        const string k_PrefabDir = "Assets/Prefabs/Bakery/";
        const string k_ShadowPath = "Assets/Sprites/World/shadow.png";
        const string k_PlazaDir = "Assets/Sprites/World/Plaza/";
        const string k_DecorDir = "Assets/Resources/Sprites/Decor/";
        // 설계 25: 밭 그림(Farm/Source~/make_farm.py), 작물 단계 그림(CropTable sprite), 재료 아이콘(ItemTable icon)
        const string k_FarmDir = "Assets/Sprites/World/Farm/";
        const string k_FishingDir = "Assets/Sprites/World/Fishing/";
        const string k_CropDir = "Assets/Resources/Sprites/Farm/";
        const string k_ItemDir = "Assets/Resources/Sprites/Items/";
        const string k_RodIconDir = "Assets/Resources/Sprites/Rods/";
        const string k_BossDir = "Assets/Resources/Sprites/Bosses/";
        const string k_RestaurantDir = "Assets/Sprites/World/Restaurant/";
        // 설계 27 밭 칸: 흙판은 굴 그림(-2000) 위 · 아치(-1995) 아래, 작물 줄 셋(칸 밑변 기준, 뒷줄부터. 줄 그림은 104칸 폭 · 익으면 26칸 높이. 밑변은 make_farm_art.py ROW_CELLS 18 · 42 · 66칸 = 이랑 셋의 아래에서 6칸).
        // 농사 타이머 · 다 익음 표시(Farm/farm_timer_XX · Resources/Sprites/Farm/Ready/<작물>, 작물마다는 실행 중 FarmView가 바꾼다)는 칸 윗변 위에 띄워 모든 그림 위에(2026-09-30 사용자: 작물에 가려지고 빵 모양이던 것),
        // 빈 밭 화살표는 칸 가운데 · 캐릭터 층(작물이 없을 때만 보이니 웜뱃이 앞에 온다)
        const int k_FieldOrder = -1997;
        const int k_PlotMarkOrder = 1000;
        const int k_PlotEmptyMarkOrder = 0;
        const float k_PlotMarkHeight = 2.55f;
        const float k_PlotEmptyMarkHeight = 1.5f;
        // 농장 입구 고정 장식(2026-09-30 사용자: 왼쪽 씨앗 자루 · 허수아비, 오른쪽 모종 작업대 · 삽과 쇠스랑). 입구 아치 바닥 기준 가로 · 세로(유닛). 길은 막지 않는다
        static readonly string[] k_FarmProps = { "farm_prop_sack", "farm_prop_scarecrow", "farm_prop_bench", "farm_prop_tools" };
        static readonly Vector3[] k_FarmPropOffsets = { new Vector3(-2.675f, -0.12f, 0f), new Vector3(-1.45f, -0.12f, 0f), new Vector3(1.55f, -0.12f, 0f), new Vector3(2.6125f, -0.12f, 0f) };
        // 빵집 입구 고정 장식(2026-10-01 사용자, 아트방 시안): 왼쪽 밀 통 · 웜뱃 제빵사, 오른쪽 칠판 · 빵 식힘대. 뜻은 농장 소품과 같다(아치 바닥 기준, 길은 막지 않는다)
        static readonly string[] k_BakeryProps = { "bakery_prop_wheat_barrel", "bakery_prop_baker", "bakery_prop_chalkboard", "bakery_prop_bread_rack" };
        static readonly Vector3[] k_BakeryPropOffsets = { new Vector3(-2.65f, -0.12f, 0f), new Vector3(-1.475f, -0.12f, 0f), new Vector3(1.2125f, -0.12f, 0f), new Vector3(2.4125f, -0.12f, 0f) };
        static readonly Vector3[] k_CropOffsets = { new Vector3(0f, 1.65f, 0f), new Vector3(0f, 1.05f, 0f), new Vector3(0f, 0.45f, 0f) };
        // 설계 11 광장 빵집 문(원점 = 구멍 밑변 가운데, 유닛): 차양은 아치 윗부분을 덮고, 간판은 문 왼쪽 띠 가운데
        const float k_AwningHeight = 1.0f;
        const float k_SignOffsetX = 1.3f;
        const float k_SignHeight = 0.5f;
        const string k_CoinPrefabPath = "Assets/Prefabs/CoinPopup.prefab";
        const string k_FontPath = "Assets/Fonts/Galmuri/Galmuri11-Bold.asset";
        const float k_TagPpu = 40f;
        const float k_Ppu = 80f;
        // 가게 유닛(웜뱃·손님) 기본 크기: 한 칸 2px, PPU 80 = 42칸 캐릭터 약 1.05유닛. 스케일은 1로 두고 크기는 PPU로 정한다
        const float k_UnitPpu = 80f;
        const int k_TimerFrames = 16;
        const int k_ReelFrames = 16;
        const int k_SmokeFrames = 12;
        const int k_BackdropOrder = -2100;
        const int k_BurrowOrder = -2000;
        const int k_ArchOrder = -1995;
        const int k_MarkerOrder = -1980;
        const int k_ShadowOrder = -900;
        // 설계 09: 웜뱃이 든 빵 층 수·높이·크기·층 간격(층 로컬). 높이·앞뒤 순서는 실행 중 WombatView이 방향에 맞춰 옮긴다
        const int k_CarryLayers = 5;
        const float k_CarryHeight = 1.05f;
        const float k_CarryScale = 0.6f;
        const float k_CarryStep = 0.3f;
        // 흙 배경: 굴 원점에서 이만큼 왼쪽 위에서 시작해 두 배 크기(타일 32칸 주기에 맞는 값)
        const float k_BackdropHalf = 32f;

        [MenuItem("ZooTycoon/Bake/Bakery")]
        public static void Bake()
        {
            Debug.Log(Run());
        }

        public static string Run()
        {
            ImportSprites();

            if (!AssetDatabase.IsValidFolder("Assets/Prefabs/Bakery"))
            {
                AssetDatabase.CreateFolder("Assets/Prefabs", "Bakery");
            }

            foreach (string old in new[] { "ShopEntrance", "ShopShelfRow", "ShopOvenRow" })
            {
                AssetDatabase.DeleteAsset(k_PrefabDir + old + ".prefab");
            }

            ShelfView shelf = BakeShelf();
            ShelfSignView shelfSign = BakeShelfSign();
            OvenView oven = BakeOven();
            CounterView counter = BakeCounter();
            MarkerView digTag = BakeDigTag();
            SpriteAnimator poop = BakePoop();
            BakeCoinPopup();
            VisitorView customer = BakeCustomer();
            BakeShop(shelf, shelfSign, oven, counter, digTag, poop, customer);
            BakePlaza(customer, poop, digTag);
            BakeFarm(BakePlot(), digTag, poop, customer);
            BakeFishing(digTag, poop, customer);
            BakeRestaurant(digTag, poop, customer);
            AssetDatabase.SaveAssets();
            return "Bakery: Shelf·ShelfSign·Oven·Counter·DigTag·Poop·SlotMarker·Bakery·Visitor·Plaza·Plot·Farm·Fishing·Restaurant";
        }

        static void ImportSprites()
        {
            Vector2 bottom = new Vector2(0.5f, 0f);
            Vector2 center = new Vector2(0.5f, 0.5f);

            // 굴 환경 A2: 피벗 = 구멍 밑변 = 띠 밑변(입구 줄 바닥 윗변)
            Import(k_SpriteDir + "arch.png", bottom);
            // 설계 47: 아트방 수조 A 「나무 장 수조」 · 도마 A 「통나무 그루터기」 · 탁자 B 「둥근 통나무 탁자」(밑변 가운데)
            Import(k_RestaurantDir + "tank.png", bottom);
            Import(k_RestaurantDir + "board.png", bottom);
            Import(k_RestaurantDir + "table.png", bottom);

            // 설계 24: 똥(poop_0·1 = 냄새 김 2프레임, Source~/make_poop.py) · 설계 41 평가단 수첩 표식(judge_mark, Source~/make_judge_mark.py)
            foreach (string name in new[] { "shelf", "shelf_sign", "oven", "oven_2", "counter", "wait", "poop_0", "poop_1", "judge_mark" })
            {
                Import(k_SpriteDir + name + ".png", bottom);
            }

            // 설계 22 · 24: 이모지 말풍선 시트(10칸 52px, BubbleTable 칸 번호). 글자 말풍선(bubble·bubble_tail)은 UI 공용 조각의 복사본이라 Import UI Sprites가 임포트한다
            VisitorSheetImporter.Import(k_SpriteDir + "wait_sheet.png", true, 52);
            VisitorSheetImporter.Import(k_SpriteDir + "bubble_sheet.png", true, 52);

            // 웜뱃 숨쉬기 4 · 걷기 8 · 눈 감은 숨쉬기 4(앞·옆) · 딴짓(시트 한 장, 칸 폭 104px). Source~/make_anim.py
            foreach (string side in new[] { "front", "back", "side" })
            {
                foreach (string suffix in IdleSuffixes.Concat(WalkSuffixes).Concat(side == "back" ? new string[0] : BlinkSuffixes))
                {
                    string path = k_SpriteDir + "wombat_" + side + suffix + ".png";
                    Import(path, CellBottom(path), k_UnitPpu);
                }

                VisitorSheetImporter.Import(k_SpriteDir + "wombat_" + side + "_fidget.png", true);
                // 굴 파기 「웅크려 퍼 던지기」 12칸, 칸 폭 120px(Source~/make_dig.py)
                VisitorSheetImporter.Import(k_SpriteDir + "wombat_" + side + "_dig.png", true, 120);
            }

            // 낚은 물고기 「만세」 2칸(칸 폭 120px, 앞모습만, Source~/make_cheer.py)
            VisitorSheetImporter.Import(k_SpriteDir + "wombat_front_cheer.png", true, 120);

            for (int i = 0; i < k_TimerFrames; i++)
            {
                Import(k_SpriteDir + TimerFrame(i) + ".png", center);
                Import(k_SpriteDir + CounterTimerFrame(i) + ".png", center);
            }

            // 설계 10: 오븐 상태 표시(Source~/make_oven_idle.py). 타이머 자리
            Import(k_SpriteDir + "oven_empty_mark.png", center);
            Import(k_SpriteDir + "oven_ready_mark.png", center);

            // 오븐 연출: 불빛은 몸통과 같은 크기·하단 가운데, 연기는 하단 가운데 = 굴뚝 입구
            foreach (string name in FxFrames())
            {
                Import(k_SpriteDir + name + ".png", bottom);
            }

            // 발밑 그림자: 격자에 맞춘 최종 모양(Source~/make_shadow.py), 흰색이라 렌더러가 검정 35%로 칠한다
            Import(k_ShadowPath, center);
            Import(k_SpriteDir + "slot_empty.png", center, k_TagPpu);

            // 설계 11 광장: 차양·계단은 아래 가운데, 간판은 가운데. 장식은 Resources(DecorationTable 경로), 아래 가운데
            Import(k_PlazaDir + "awning.png", bottom);
            Import(k_PlazaDir + "fishing_door.png", bottom);
            Import(k_PlazaDir + "restaurant_door.png", bottom);
            Import(k_PlazaDir + "sign.png", center);
            Import(k_PlazaDir + "stairs.png", bottom);
            Import(k_PlazaDir + "statue.png", bottom);
            ImportVillage();

            foreach (string path in System.IO.Directory.GetFiles(k_DecorDir, "*.png"))
            {
                Import(path.Replace('\\', '/'), bottom);
            }

            // 설계 25: 밭·작물 단계는 아래 가운데(같은 밑변에 겹친다), 재료 아이콘은 가운데. 농사 타이머 · 다 익음 표시는 오븐 표시처럼 가운데
            Import(k_FarmDir + "plot.png", bottom);
            Import(k_FarmDir + "plot_manure.png", bottom);

            for (int i = 0; i < k_TimerFrames; i++)
            {
                Import(k_FarmDir + FarmTimerFrame(i) + ".png", center);
            }

            // 다 익음 표시는 작물마다(CropTable readyMark), 가운데 피벗이라 작물 단계 그림(발끝 피벗)과 폴더를 나눈다
            foreach (string path in System.IO.Directory.GetFiles(k_CropDir + "Ready/", "*.png"))
            {
                Import(path.Replace('\\', '/'), center);
            }
            Import(k_FarmDir + "farm_sparkle_0.png", center);
            Import(k_FarmDir + "farm_sparkle_1.png", center);
            // 설계 39: 내려가는 계단은 위 가운데(그림 윗변 = 방 바닥선 = 계단 굴 윗변) · 아트방 A 「흙 계단」(2층부터 위 구멍, 아래 가운데 = 띠 밑변)
            Import(k_FarmDir + "stairs_down.png", new Vector2(0.5f, 1f));
            Import(k_FarmDir + "stairs_up.png", bottom);

            foreach (string prop in k_FarmProps)
            {
                Import(k_FarmDir + prop + ".png", bottom);
            }

            foreach (string prop in k_BakeryProps)
            {
                Import(k_SpriteDir + prop + ".png", bottom);
            }

            foreach (string path in System.IO.Directory.GetFiles(k_CropDir, "*.png"))
            {
                Import(path.Replace('\\', '/'), bottom);
            }

            foreach (string path in System.IO.Directory.GetFiles(k_ItemDir, "*.png"))
            {
                Import(path.Replace('\\', '/'), center);
            }

            // 설계 46 대 사기 시트 칩 아이콘(아트방, 빵 아이콘과 같은 결)
            foreach (string path in System.IO.Directory.GetFiles(k_RodIconDir, "*.png"))
            {
                Import(path.Replace('\\', '/'), center);
            }

            // 설계 50 낚인 대물(아트방, BossTable sprite): 드러나는 연출과 낚시 소식의 그림
            foreach (string path in System.IO.Directory.GetFiles(k_BossDir, "*.png"))
            {
                Import(path.Replace('\\', '/'), center);
            }

            // 타일: 굴 그림이 픽셀을 읽고, 흙 배경은 Tiled로 깐다(왼쪽 위 피벗)
            Import(k_SpriteDir + "floor_tile.png", new Vector2(0f, 1f), k_TagPpu, true);
            Import(k_SpriteDir + "wall_tile.png", new Vector2(0f, 1f), k_TagPpu, true);
            Import(k_SpriteDir + "wall_face.png", new Vector2(0f, 1f), k_TagPpu, true);
            // 설계 39: 농장 6층부터 붉은 흙(아트방 C, 빵집 타일과 크기 · 결이 같다)
            Import(k_FarmDir + "floor_tile_red.png", new Vector2(0f, 1f), k_TagPpu, true);
            // 광장 냇물과 낚시터 호수는 서로 다른 물결을 쓰고 흙 면은 공유한다.
            foreach (string tile in WaterTiles)
            {
                Import(k_PlazaDir + tile + ".png", new Vector2(0f, 1f), k_TagPpu, true);
                Import(k_FishingDir + tile + ".png", new Vector2(0f, 1f), k_TagPpu, true);
            }
            Import(k_FishingDir + "stream_face.png", new Vector2(0f, 1f), k_TagPpu, true);

            // 설계 53 · 61(아트방, 오면 임포트): 좌대(발끝) · 다리 널판(bridge, 가운데 · 반복) · 끌려 나오는 잔해 = 상자(가운데)
            foreach (string name in new[] { "seat" }.Where(name => System.IO.File.Exists(k_FishingDir + name + ".png")))
            {
                Import(k_FishingDir + name + ".png", bottom);
            }

            // 다리는 두 장 한 벌 9-slice(아트방 B 널 테두리 2026-10-14): 세로 bridge(좌우 난간 12 · 아래 끝 16 · 위 끝 16) · 가로 전용 bridge_side(좌우 끝 16 · 아래 앞 난간 20 · 위 뒤 난간 12). 끝 장식이 테에 있어 끊기지 않는다
            if (System.IO.File.Exists(k_FishingDir + "bridge.png"))
            {
                Import(k_FishingDir + "bridge.png", center, k_Ppu, false, new Vector4(12f, 16f, 12f, 16f));
            }

            if (System.IO.File.Exists(k_FishingDir + "bridge_side.png"))
            {
                Import(k_FishingDir + "bridge_side.png", center, k_Ppu, false, new Vector4(16f, 20f, 16f, 12f));
            }

            // 떠내려온 상자(아트방 crate, 발끝 피벗 — Core가 자리를 그림 발끝으로 쓴다)
            if (System.IO.File.Exists(k_FishingDir + "crate.png"))
            {
                Import(k_FishingDir + "crate.png", bottom);
            }

            foreach (string path in System.IO.Directory.GetFiles(k_FishingDir, "debris_*.png"))
            {
                Import(path.Replace('\\', '/'), center);
            }
            foreach (string fish in FishSwims)
            {
                Import(k_FishingDir + fish + ".png", center);
            }

            // 낚시 점원 오두막(아트방 B 「미끼 노점」 원본 그대로, 발끝 가운데)
            Import(k_FishingDir + "fishing_hut.png", bottom);
            Import(k_FishingDir + "stake.png", bottom);
            Import(k_FishingDir + "stake_locked.png", bottom);
            Import(k_FishingDir + "stake_star.png", center);
            // 설계 46 소용돌이 업그레이드: 되돌리는 물고기 자리의 물 소용돌이 네 칸(아트방)
            for (int i = 0; i < 4; i++)
            {
                Import(k_FishingDir + "whirl_" + i + ".png", center);
            }

            // 감기 게이지(아트방 B 「릴」 16칸, 00 = 0%): 피벗 = 릴 가운데(왼쪽 15px · 아래 15px / 40×30)
            for (int i = 0; i < k_ReelFrames; i++)
            {
                Import(k_FishingDir + ReelFrame(i) + ".png", new Vector2(0.375f, 0.5f));
            }

            // 낚싯줄 찌(아트방 A 「동글 찌」): 피벗 = 맨 위 가운데(줄이 닿는 막대 끝)
            Import(k_FishingDir + "bobber_0.png", new Vector2(0.5f, 1f));
            Import(k_FishingDir + "bobber_1.png", new Vector2(0.5f, 1f));

            // 설계 52: 둑 띠(bank, 둑 선을 따라 Tiled) · 둑 · 물 소품(bank_* · water_*, 아트방, 피벗 아래 가운데 · 발끝)
            foreach (string decor in DecorFiles())
            {
                Import(decor, bottom);
            }

            // 손에 드는 낚싯대(아트방, Source~/make_rods.py): 피벗 = 손이 쥐는 점(그림 왼쪽 아래 기준 칸, 그 칸 가운데를 대 축이 지난다)
            foreach ((string name, int x, int y) in RodGrips)
            {
                string path = k_FishingDir + name + ".png";
                byte[] png = System.IO.File.ReadAllBytes(path);
                int width = png[16] << 24 | png[17] << 16 | png[18] << 8 | png[19];
                int height = png[20] << 24 | png[21] << 16 | png[22] << 8 | png[23];
                Import(path, new Vector2((x + 0.5f) * 2f / width, (y + 0.5f) * 2f / height));
            }
            Import(k_FarmDir + "wall_tile_red.png", new Vector2(0f, 1f), k_TagPpu, true);
            Import(k_FarmDir + "wall_face_red.png", new Vector2(0f, 1f), k_TagPpu, true);

            foreach (string name in new[] { "b01", "b02", "b03" })
            {
                Import(k_BreadDir + name + ".png", center);
            }
        }

        static void Import(string path, Vector2 pivot, float ppu = k_Ppu, bool tile = false, Vector4 border = default)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            TextureImporter ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = TextureImporterType.Sprite;
            ti.spriteImportMode = SpriteImportMode.Single;
            ti.spritePixelsPerUnit = ppu;
            ti.filterMode = FilterMode.Point;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.mipmapEnabled = false;
            ti.isReadable = tile;
            ti.wrapMode = tile ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            TextureImporterSettings settings = new TextureImporterSettings();
            ti.ReadTextureSettings(settings);
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = pivot;
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteBorder = border;
            ti.SetTextureSettings(settings);
            ti.SaveAndReimport();
        }

        // 발끝 가운데 피벗을 한 칸(2px) 경계로. 폭이 홀수 칸이면(웜뱃 옆모습 74·78px) 가운데가 칸 중간이라 그림자 격자와 반 칸 어긋난다
        static Vector2 CellBottom(string path)
        {
            ((TextureImporter)AssetImporter.GetAtPath(path)).GetSourceTextureWidthAndHeight(out int width, out int _);
            return new Vector2(width / 4 * 2f / width, 0f);
        }

        static Sprite Load(string name)
        {
            return AssetDatabase.LoadAssetAtPath<Sprite>(k_SpriteDir + name + ".png");
        }

        // 시트의 잘린 칸들을 번호(_0, _1, …, _10) 순으로(이름 순이면 _10이 _2 앞에 온다)
        static Sprite[] LoadFrames(string name)
        {
            return AssetDatabase.LoadAllAssetRepresentationsAtPath(k_SpriteDir + name + ".png").OfType<Sprite>()
                .OrderBy(s => int.Parse(s.name.Substring(s.name.LastIndexOf('_') + 1))).ToArray();
        }

        // ---------- 사물 ----------

        // 진열대 하나. 피벗 = 밑변 가운데. 손님이 서는 자리는 Core BakeryLayout.
        // 빵 아이콘은 밑이 빵 상자 바닥에 앉는다(ShelfView.m_seat, 높이는 빵을 놓을 때 정한다. 여기는 식빵 자리)
        static ShelfView BakeShelf()
        {
            GameObject go = new GameObject("Shelf");
            go.AddComponent<SortingGroup>();
            SpriteRenderer body = Renderer(go.transform, "Body", Load("shelf"), Vector3.zero, 0);
            SpriteRenderer icon = Renderer(go.transform, "Icon", null, new Vector3(0f, 0.86f, 0f), 1);

            ShelfView view = go.AddComponent<ShelfView>();
            Set(view, "m_body", body);
            Set(view, "m_icon", icon);
            return Save(go, view, "Shelf");
        }

        // 진열대 재고 표지판(칠판 입간판, Source~/make_shelf_sign.py). 피벗 = 다리 밑변 가운데, 자리는 Core BakeryLayout.ShelfSignBase.
        // 분필 숫자는 칠판 가운데(발끝에서 15.5칸 위)
        static ShelfSignView BakeShelfSign()
        {
            GameObject go = new GameObject("ShelfSign");
            go.AddComponent<SortingGroup>();
            Renderer(go.transform, "Body", Load("shelf_sign"), Vector3.zero, 0);
            TextMeshPro text = WorldText(go.transform, "Stock", new Vector3(0f, 15.5f / BurrowShape.k_PixelsPerUnit, 0f), 1);
            text.rectTransform.sizeDelta = new Vector2(0.4f, 0.35f);

            ShelfSignView view = go.AddComponent<ShelfSignView>();
            Set(view, "m_stockText", text);
            return Save(go, view, "ShelfSign");
        }

        static OvenView BakeOven()
        {
            GameObject go = new GameObject("Oven");
            go.AddComponent<SortingGroup>();
            SpriteRenderer body = Renderer(go.transform, "Body", Load("oven"), Vector3.zero, 0);
            // 오븐 연출: 아궁이 불빛은 몸통 바로 위, 굴뚝 연기는 그 위·타이머 뒤. 연기 높이는 OvenView.SetLook이 흙/벽돌에 맞춘다
            SpriteRenderer fire = Renderer(go.transform, "Fire", null, Vector3.zero, 1);
            fire.enabled = false;
            SpriteAnimator fireAnimator = fire.gameObject.AddComponent<SpriteAnimator>();
            Set(fireAnimator, "m_renderer", fire);
            SpriteRenderer smoke = Renderer(go.transform, "Smoke", null, new Vector3(0f, 1.425f, 0f), 2);
            smoke.enabled = false;
            SpriteAnimator smokeAnimator = smoke.gameObject.AddComponent<SpriteAnimator>();
            Set(smokeAnimator, "m_renderer", smoke);
            // 굽기 타이머(20칸 원): 흙 오븐 굴뚝(1.425) 위 0.37(2026-09-30 원본 격자 오븐, 아트방)
            Sprite[] timerFrames = new Sprite[k_TimerFrames];

            for (int i = 0; i < k_TimerFrames; i++)
            {
                timerFrames[i] = Load(TimerFrame(i));
            }

            SpriteRenderer timer = Renderer(go.transform, "Timer", timerFrames[0], new Vector3(0f, 1.795f, 0f), 3);
            // 설계 10: 빈 오븐 화살표·다 구움 원판은 타이머 자리, 개수 글자는 원판 오른쪽 아래
            SpriteRenderer emptyMark = Renderer(go.transform, "EmptyMark", Load("oven_empty_mark"), new Vector3(0f, 1.795f, 0f), 3);
            emptyMark.enabled = false;
            SpriteRenderer readyMark = Renderer(go.transform, "ReadyMark", Load("oven_ready_mark"), new Vector3(0f, 1.795f, 0f), 3);
            readyMark.enabled = false;
            TextMeshPro ready = WorldText(go.transform, "Ready", new Vector3(0.4f, 1.595f, 0f), 4);

            OvenView view = go.AddComponent<OvenView>();
            Set(view, "m_body", body);
            Set(view, "m_timer", timer);
            Set(view, "m_fire", fire);
            Set(view, "m_fireAnimator", fireAnimator);
            SetArray(view, "m_baseFire", Frames("oven_fire", "_0", "_1", "_2", "_3"));
            SetArray(view, "m_upgradedFire", Frames("oven_2_fire", "_0", "_1", "_2", "_3"));
            Set(view, "m_smoke", smoke);
            Set(view, "m_smokeAnimator", smokeAnimator);
            SetArray(view, "m_graySmoke", Frames("smoke_gray", SmokeSuffixes()));
            SetArray(view, "m_whiteSmoke", Frames("smoke_white", SmokeSuffixes()));
            SetArray(view, "m_timerFrames", timerFrames);
            Set(view, "m_readyText", ready);
            Set(view, "m_emptyMark", emptyMark);
            Set(view, "m_readyMark", readyMark);
            Set(view, "m_baseBody", Load("oven"));
            Set(view, "m_upgradedBody", Load("oven_2"));
            return Save(go, view, "Oven");
        }

        // 계산대. 피벗 = 계산대 줄 윗변 가운데(옛 구역과 같은 오프셋)
        static CounterView BakeCounter()
        {
            GameObject root = new GameObject("Counter");
            CounterView counter = root.AddComponent<CounterView>();
            // 몸체 + 출력기는 SortingGroup(밑변 = 계산대 위치)으로 묶는다. 안 묶으면 출력기의 order 3이 전역이라 계산대 앞에 선 웜뱃 위에 그려진다(2026-09-25). 웜뱃은 그룹 밖(root 자식)
            // 설계 18: 프리팹 원점 = 계산대 밑변(진열대·오븐과 같다). 옛 「계산대 줄 윗변」 원점은 자유 배치에서 그림이 1.55 아래로 어긋났다
            GameObject body = Child(root.transform, "Body", Vector3.zero);
            body.AddComponent<SortingGroup>();
            SpriteRenderer counterBody = Renderer(body.transform, "Counter", Load("counter"), Vector3.zero, 0);
            Set(counter, "m_body", counterBody);
            Set(counter, "m_wombat", BakeWombat(root.transform, new Vector3(0f, 0.4f, 0f)));
            // 2026-09-25 사용자 선택 C: 영수증 출력기(Source~/make_counter_timer.py). 늘 계산대 위에 있고 계산 중에 영수증이 올라온다.
            // 자리는 계산대 왼쪽, 출력기 밑 외곽선이 통나무 켠 윗면 앞쪽(계산대 밑에서 16칸 위, 2026-09-29 소품 C)에 서게 가운데 = (−0.6, +0.75)
            Sprite[] timerFrames = new Sprite[k_TimerFrames];

            for (int i = 0; i < k_TimerFrames; i++)
            {
                timerFrames[i] = Load(CounterTimerFrame(i));
            }

            SpriteRenderer timer = Renderer(body.transform, "Timer", timerFrames[0], new Vector3(-0.6f, 0.75f, 0f), 3);
            Set(counter, "m_timer", timer);
            SetArray(counter, "m_timerFrames", timerFrames);
            return Save(root, counter, "Counter");
        }

        static readonly string[] IdleSuffixes = { "", "_1", "_2", "_3" };
        static readonly string[] WalkSuffixes = { "_walk_0", "_walk_1", "_walk_2", "_walk_3", "_walk_4", "_walk_5", "_walk_6", "_walk_7" };
        static readonly string[] BlinkSuffixes = { "_blink_0", "_blink_1", "_blink_2", "_blink_3" };

        // 웜뱃(빵집 계산대·광장 공용). 가게 유닛 기본 크기(k_UnitPpu), 스케일 1. 숨쉬기 4 · 걷기 8 · 딴짓(2026-09-29 B3, Source~/make_anim.py)
        static WombatView BakeWombat(Transform parent, Vector3 position)
        {
            SpriteRenderer wombat = Renderer(parent, "Wombat", Load("wombat_front"), position, 0);
            SpriteAnimator animator = wombat.gameObject.AddComponent<SpriteAnimator>();
            Set(animator, "m_renderer", wombat);
            SpriteRenderer shadow = Shadow(wombat.transform);
            // 프레임 시간은 WombatView 기본값(m_idleSeconds · m_walkSeconds)
            WombatView mover = wombat.gameObject.AddComponent<WombatView>();
            Set(mover, "m_animator", animator);
            Set(mover, "m_renderer", wombat);
            Set(mover, "m_shadow", shadow);
            // 옆모습(손님 동선 설계 v0.2): 오른쪽 보는 그림, 왼쪽은 뒤집기
            foreach (string side in new[] { "front", "back", "side" })
            {
                SetArray(mover, "m_" + side + "Idle", Frames("wombat_" + side, IdleSuffixes));
                SetArray(mover, "m_" + side + "Walk", Frames("wombat_" + side, WalkSuffixes));
                SetArray(mover, "m_" + side + "Fidget", LoadFrames("wombat_" + side + "_fidget"));
                SetArray(mover, "m_" + side + "Dig", LoadFrames("wombat_" + side + "_dig"));
            }

            SetArray(mover, "m_frontCheer", LoadFrames("wombat_front_cheer"));

            SetArray(mover, "m_frontBlink", Frames("wombat_front", BlinkSuffixes));
            SetArray(mover, "m_sideBlink", Frames("wombat_side", BlinkSuffixes));

            // 설계 22: 머리 위 이모지 말풍선·글자 말풍선(웜뱃 키 1.1)
            BakeBubbles(wombat.transform, mover, k_WombatHeight);
            // 설계 09: 든 빵 층(아래부터 5개, 앞발에서 위로). 크기는 부모 Carry가 정하고 층은 스케일 1(튀기 연출이 1로 되돌린다)
            GameObject carry = Child(wombat.transform, "Carry", new Vector3(0f, k_CarryHeight, 0f));
            carry.transform.localScale = Vector3.one * k_CarryScale;
            SerializedObject so = new SerializedObject(mover);
            SerializedProperty layers = so.FindProperty("m_carry");
            layers.arraySize = k_CarryLayers;

            for (int i = 0; i < k_CarryLayers; i++)
            {
                SpriteRenderer layer = Renderer(carry.transform, "Layer" + i, null, new Vector3(0f, i * k_CarryStep, 0f), 51 + i);
                layer.enabled = false;
                layers.GetArrayElementAtIndex(i).objectReferenceValue = layer;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            return mover;
        }

        // 파기 비용 태그: 칸 가운데에 태그만. 탭 영역 = 태그
        // 물길 물결 네 칸(아트방, 0번 = 옛 water_tile)
        static readonly string[] WaterTiles = { "water_tile_0", "water_tile_1", "water_tile_2", "water_tile_3" };

        // 물속 물고기 그림(이름 = 재료 id + _swim). 설계 61 명물 왕메기는 옛 대물 그림(fish_boss_swim → fish_king_catfish_swim)
        static readonly string[] FishSwims = { "fish_minnow_swim", "fish_crucian_swim", "fish_catfish_swim", "fish_king_catfish_swim" };

        // 손에 드는 낚싯대(곧음 · 감을 때 살짝 휨 · 달릴 때 크게 휨) · 손이 쥐는 점 칸(그림 왼쪽 아래 기준, 아트방 make_rods.py가 출력)
        static readonly (string Name, int X, int Y)[] RodGrips = { ("rod_bamboo_1", 3, 6), ("rod_bamboo_1_pull", 3, 6), ("rod_bent", 3, 6) };

        static MarkerView BakeDigTag()
        {
            GameObject root = new GameObject("DigTag");
            (SpriteRenderer bg, TextMeshPro text) = Tag(root.transform, 0f);
            MarkerView view = root.AddComponent<MarkerView>();
            Set(view, "m_body", bg);
            Set(view, "m_text", text);
            return Save(root, view, "DigTag");
        }

        // 설계 24: 웜뱃 똥. 발끝 가운데 피벗(깊이는 발끝 정렬), 냄새 김 프레임은 BakeryView가 돌린다
        static SpriteAnimator BakePoop()
        {
            GameObject root = new GameObject("Poop");
            SpriteRenderer body = root.AddComponent<SpriteRenderer>();
            body.sprite = Load("poop_0");
            SpriteAnimator animator = root.AddComponent<SpriteAnimator>();
            Set(animator, "m_renderer", body);
            return Save(root, animator, "Poop");
        }


        // ---------- 손님 · 가게 ----------

        // 연출 1차: 기존 코인 팝업 프리팹에 금액 글자를 붙인다(스프라이트·수치는 그대로)
        static void BakeCoinPopup()
        {
            GameObject root = PrefabUtility.LoadPrefabContents(k_CoinPrefabPath);
            Transform old = root.transform.Find("Amount");

            if (old != null)
            {
                Object.DestroyImmediate(old.gameObject);
            }

            // 코인은 가게 그림 위에(오븐·손님 뒤로 가려지지 않게), 금액 글자는 코인 윗테 위에(코인 반높이 0.275 + 글자 반높이 약 0.14)
            root.GetComponent<SpriteRenderer>().sortingOrder = 59;
            TextMeshPro amount = WorldText(root.transform, "Amount", new Vector3(0f, 0.42f, 0f), 60);
            amount.fontSize = 3.5f;
            amount.color = new Color(1f, 0.93f, 0.55f);
            Set(root.GetComponent<CoinPopup>(), "m_amountText", amount);
            PrefabUtility.SaveAsPrefabAsset(root, k_CoinPrefabPath);
            PrefabUtility.UnloadPrefabContents(root);
        }

        // 손님 몸체: 루트(SpriteAnimator) → ModelRoot(크기) → Sprite + Shadow(납작한 타원). 외형은 VisitorTable 행이 실행 중에 채운다
        static VisitorView BakeCustomer()
        {
            GameObject root = new GameObject("Visitor");
            GameObject model = Child(root.transform, "ModelRoot", Vector3.zero);
            SpriteRenderer sprite = Renderer(model.transform, "Sprite", null, Vector3.zero, 0);
            SpriteRenderer shadow = Shadow(model.transform);
            SpriteAnimator animator = root.AddComponent<SpriteAnimator>();
            Set(animator, "m_renderer", sprite);

            // 집은 빵. 머리 위 말풍선(이모지 시트·글자 상자)은 BakeBubbles, 머리 높이는 외형마다 달라 실행 중에 맞춘다
            SpriteRenderer carry = Renderer(root.transform, "Carry", null, new Vector3(0f, 0.9f, 0f), 51);
            carry.transform.localScale = Vector3.one * 0.7f;

            VisitorView customer = root.AddComponent<VisitorView>();
            Set(customer, "m_modelRoot", model.transform);
            Set(customer, "m_spriteRenderer", sprite);
            Set(customer, "m_shadowRenderer", shadow);
            Set(customer, "m_animator", animator);
            Set(customer, "m_coinPrefab", AssetDatabase.LoadAssetAtPath<CoinPopup>(k_CoinPrefabPath));
            Set(customer, "m_carry", carry);
            BakeBubbles(root.transform, customer, 0.8f);
            // 설계 41 평가단 수첩 표식(아트방 「수첩과 연필」): 말풍선 자리, 높이는 실행 중에 맞춘다
            Set(customer, "m_mark", Renderer(root.transform, "Mark", Load("judge_mark"), new Vector3(0f, 0.8f, 0f), 50));
            return Save(root, customer, "Visitor");
        }

        // 설계 22: 머리 위 이모지 말풍선(bubble_sheet 칸, order 50)과 글자 말풍선(bubble 9-slice 상자 53 + 글 54). 필드 이름은 VisitorView·WombatView 공통
        const float k_WombatHeight = 1.15f;

        static void BakeBubbles(Transform parent, Object view, float height)
        {
            Sprite[] frames = LoadFrames("bubble_sheet");
            SpriteRenderer bubble = Renderer(parent, "Bubble", frames[0], new Vector3(0f, height, 0f), 50);
            SpriteRenderer say = Renderer(parent, "Say", Load("bubble"), new Vector3(0f, height + Bubbles.SayLift, 0f), 53);
            say.drawMode = SpriteDrawMode.Sliced;
            say.size = new Vector2(0.8f, 0.4f);
            SpriteRenderer sayTail = Renderer(say.transform, "Tail", Load("bubble_tail"), new Vector3(0f, 0.025f, 0f), 54);
            TextMeshPro sayText = WorldText(say.transform, "Text", new Vector3(0f, 0.2f, 0f), 55);
            sayText.fontSize = 2.5f;
            sayText.rectTransform.sizeDelta = new Vector2(3f, 0.4f);
            Set(view, "m_bubble", bubble);
            SetArray(view, "m_bubbleFrames", frames);
            Set(view, "m_say", say);
            Set(view, "m_sayTail", sayTail);
            Set(view, "m_sayText", sayText);
        }

        // Shop 루트: 흙 배경(무한 벽 타일) + 굴 그림(실행 중 생성) + 입구 아치
        static void BakeShop(ShelfView shelf, ShelfSignView shelfSign, OvenView oven, CounterView counter, MarkerView digTag, SpriteAnimator poop, VisitorView customer)
        {
            GameObject root = new GameObject("Bakery");
            SpriteRenderer backdrop = Renderer(root.transform, "Backdrop", Load("wall_tile"), new Vector3(-k_BackdropHalf, k_BackdropHalf, 0f), k_BackdropOrder);
            backdrop.drawMode = SpriteDrawMode.Tiled;
            backdrop.tileMode = SpriteTileMode.Continuous;
            backdrop.size = new Vector2(k_BackdropHalf * 2f, k_BackdropHalf * 2f);
            SpriteRenderer burrow = Renderer(root.transform, "Burrow", null, Vector3.zero, k_BurrowOrder);
            // 아치 그림 53칸 높이가 입구 줄(80칸) 밑변에 닿게: 윗변 = 27칸 = 0.675유닛 아래
            SpriteRenderer arch = Renderer(root.transform, "Arch", Load("arch"), new Vector3(0f, -BurrowShape.k_EntranceFloorTop / BurrowShape.k_PixelsPerUnit, 0f), k_ArchOrder);
            GameObject props = Child(root.transform, "EntranceProps", arch.transform.localPosition);

            for (int i = 0; i < k_BakeryProps.Length; i++)
            {
                SpriteRenderer prop = Renderer(props.transform, k_BakeryProps[i], Load(k_BakeryProps[i]), k_BakeryPropOffsets[i], 0);
                prop.spriteSortPoint = SpriteSortPoint.Pivot;
            }

            BakeryView view = root.AddComponent<BakeryView>();
            Set(view, "m_shelfPrefab", shelf);
            Set(view, "m_shelfSignPrefab", shelfSign);
            Set(view, "m_ovenPrefab", oven);
            Set(view, "m_counterPrefab", counter);
            Set(view, "m_digTagPrefab", digTag);
            Set(view, "m_poopPrefab", poop);
            Set(view, "m_popupPrefab", AssetDatabase.LoadAssetAtPath<CoinPopup>(k_CoinPrefabPath));
            SetArray(view, "m_poopFrames", Frames("poop", "_0", "_1"));
            Set(view, "m_ghostShelf", Load("shelf"));
            Set(view, "m_ghostOven", Load("oven"));
            Set(view, "m_ghostCounter", Load("counter"));
            Set(view, "m_burrow", burrow);
            Set(view, "m_arch", arch.transform);
            SetBurrowTextures(view);
            BakeryVisitorSpawner spawner = root.AddComponent<BakeryVisitorSpawner>();
            Set(spawner, "m_prefab", customer);
            Save(root, view, "Bakery");
        }

        static void ImportVillage()
        {
            Vector2 bottom = new Vector2(0.5f, 0f);
            foreach (string name in new[]
            {
                "leaf_boat", "trader_boat", "mooring", "shore_home", "shore_lamp", "spring_head", "bank_bloom", "moss_stone",
                "spring_fall_0", "spring_fall_1", "spring_fall_2", "spring_fall_3", "trader_stall", "stepping_stones",
            })
            {
                Import(k_PlazaDir + name + ".png", bottom);
            }

            foreach (string name in new[] { "bank_reeds", "water_lily", "water_rock" })
            {
                Import(k_FishingDir + name + ".png", bottom);
            }
        }

        static void SetVillageArt(PlazaView view)
        {
            Set(view, "m_leafBoat", AssetDatabase.LoadAssetAtPath<Sprite>(k_PlazaDir + "leaf_boat.png"));
            Set(view, "m_traderBoat", AssetDatabase.LoadAssetAtPath<Sprite>(k_PlazaDir + "trader_boat.png"));
            Set(view, "m_mooring", AssetDatabase.LoadAssetAtPath<Sprite>(k_PlazaDir + "mooring.png"));
            Set(view, "m_shoreHome", AssetDatabase.LoadAssetAtPath<Sprite>(k_PlazaDir + "shore_home.png"));
            Set(view, "m_homeBoard", AssetDatabase.LoadAssetAtPath<Sprite>(k_SpriteDir + "shelf_sign.png"));
            SetArray(view, "m_gifts", new[]
            {
                AssetDatabase.LoadAssetAtPath<Sprite>(k_SpriteDir + "bakery_prop_chalkboard.png"),
                AssetDatabase.LoadAssetAtPath<Sprite>(k_DecorDir + "plant_pot.png"),
                AssetDatabase.LoadAssetAtPath<Sprite>(k_DecorDir + "bench_log.png"),
                AssetDatabase.LoadAssetAtPath<Sprite>(k_DecorDir + "bench_iron.png"),
                AssetDatabase.LoadAssetAtPath<Sprite>(k_FarmDir + "farm_prop_sack.png"),
                AssetDatabase.LoadAssetAtPath<Sprite>(k_FishingDir + "bank_bucket.png"),
            });
            Set(view, "m_homePaper", AssetDatabase.LoadAssetAtPath<Sprite>(k_SpriteDir + "judge_mark.png"));
            Set(view, "m_homeStair", AssetDatabase.LoadAssetAtPath<Sprite>(k_FarmDir + "stairs_down.png"));
            Set(view, "m_homeShadow", AssetDatabase.LoadAssetAtPath<Sprite>(k_ShadowPath));
            Set(view, "m_cartCrate", AssetDatabase.LoadAssetAtPath<Sprite>(k_FishingDir + "crate.png"));
            Set(view, "m_cartWheel", AssetDatabase.LoadAssetAtPath<Sprite>(k_SpriteDir + "oven_timer_00.png"));
            Set(view, "m_shoreLamp", AssetDatabase.LoadAssetAtPath<Sprite>(k_PlazaDir + "shore_lamp.png"));
            Set(view, "m_springHead", AssetDatabase.LoadAssetAtPath<Sprite>(k_PlazaDir + "spring_head.png"));
            Set(view, "m_traderStall", AssetDatabase.LoadAssetAtPath<Sprite>(k_PlazaDir + "trader_stall.png"));
            Set(view, "m_steppingStones", AssetDatabase.LoadAssetAtPath<Sprite>(k_PlazaDir + "stepping_stones.png"));
            Set(view, "m_bankBloom", AssetDatabase.LoadAssetAtPath<Sprite>(k_PlazaDir + "bank_bloom.png"));
            Set(view, "m_mossStone", AssetDatabase.LoadAssetAtPath<Sprite>(k_PlazaDir + "moss_stone.png"));
            Set(view, "m_bankReeds", AssetDatabase.LoadAssetAtPath<Sprite>(k_FishingDir + "bank_reeds.png"));
            Set(view, "m_waterLily", AssetDatabase.LoadAssetAtPath<Sprite>(k_FishingDir + "water_lily.png"));
            Set(view, "m_waterRock", AssetDatabase.LoadAssetAtPath<Sprite>(k_FishingDir + "water_rock.png"));
            Set(view, "m_minnow", AssetDatabase.LoadAssetAtPath<Sprite>(k_FishingDir + "fish_minnow_swim.png"));
            SetArray(view, "m_fallFrames", Enumerable.Range(0, 4).Select(i => AssetDatabase.LoadAssetAtPath<Sprite>(k_PlazaDir + "spring_fall_" + i + ".png")).ToArray());
        }

        // 설계 11: 굴 밖 광장. 굴 그림·빵집 문·계단·장식 자리는 실행 중 PlazaView가 Core 배치(PlazaLayout)대로 놓는다
        static void BakePlaza(VisitorView customer, SpriteAnimator poop, MarkerView digTag)
        {
            GameObject root = new GameObject("Plaza");
            SpriteRenderer backdrop = Renderer(root.transform, "Backdrop", Load("wall_tile"), new Vector3(-k_BackdropHalf, k_BackdropHalf, 0f), k_BackdropOrder);
            backdrop.drawMode = SpriteDrawMode.Tiled;
            backdrop.tileMode = SpriteTileMode.Continuous;
            backdrop.size = new Vector2(k_BackdropHalf * 2f, k_BackdropHalf * 2f);
            SpriteRenderer burrow = Renderer(root.transform, "Burrow", null, Vector3.zero, k_BurrowOrder);

            // 설계 25 · 44: 곳으로 가는 문(PlazaConfigTable doors와 같은 곳). 빵집 문은 차양, 간판은 계단 쪽에서 비킨다(빵집 왼쪽 · 농장 오른쪽)
            GameObject door = Child(root.transform, "BakeryDoor", Vector3.zero);
            Renderer(door.transform, "Arch", Load("arch"), Vector3.zero, k_ArchOrder);
            Renderer(door.transform, "Awning", AssetDatabase.LoadAssetAtPath<Sprite>(k_PlazaDir + "awning.png"), new Vector3(0f, k_AwningHeight, 0f), k_ArchOrder + 1);
            TextMeshPro sign = DoorSign(door.transform, -k_SignOffsetX);
            GameObject farmDoor = Child(root.transform, "FarmDoor", Vector3.zero);
            Renderer(farmDoor.transform, "Arch", Load("arch"), Vector3.zero, k_ArchOrder);
            TextMeshPro farmSign = DoorSign(farmDoor.transform, k_SignOffsetX);
            // 설계 44: 낚시터 문(왼쪽 끝 칸, 간판은 바깥쪽 왼쪽 — 빵집 간판과 겹치지 않게). 그림이 올 때까지 빵집 아치
            GameObject fishingDoor = Child(root.transform, "FishingDoor", Vector3.zero);
            Renderer(fishingDoor.transform, "Arch", Load("arch"), Vector3.zero, k_ArchOrder);
            // 아트방 5번 B 「물고기 간판」: 아치 위 나무 물고기 장식(아치 꼭대기 위 6칸까지), 이름은 판자 없이 몸통 가운데 이름 판에 진갈색. 자리는 Plaza/Source~/make_fishing_door.py가 출력
            Renderer(fishingDoor.transform, "Deco", AssetDatabase.LoadAssetAtPath<Sprite>(k_PlazaDir + "fishing_door.png"), new Vector3(0.0375f, 0.55f, 0f), k_ArchOrder + 1);
            TextMeshPro fishingSign = WorldText(fishingDoor.transform, "SignText", new Vector3(-0.025f, 0.975f, 0f), k_ArchOrder + 2);
            fishingSign.rectTransform.sizeDelta = new Vector2(0.85f, 0.3f);
            fishingSign.color = new Color32(66, 40, 32, 255);
            // 설계 47: 횟집 문(오른쪽 끝 칸). 아트방 A 「노렌 차양」: 아치 위 나무 들보 이름 판 + 남색 천 세 자락, 이름은 들보 판 가운데에 진갈색(낚시터 문과 같은 방식)
            GameObject restaurantDoor = Child(root.transform, "RestaurantDoor", Vector3.zero);
            Renderer(restaurantDoor.transform, "Arch", Load("arch"), Vector3.zero, k_ArchOrder);
            Renderer(restaurantDoor.transform, "Deco", AssetDatabase.LoadAssetAtPath<Sprite>(k_PlazaDir + "restaurant_door.png"), new Vector3(0.0113f, 0.65f, 0f), k_ArchOrder + 1);
            TextMeshPro restaurantSign = WorldText(restaurantDoor.transform, "SignText", new Vector3(0.0113f, 1.2f, 0f), k_ArchOrder + 2);
            restaurantSign.rectTransform.sizeDelta = new Vector2(0.85f, 0.3f);
            restaurantSign.color = new Color32(66, 40, 32, 255);
            List<(string to, Transform root, TextMeshPro sign)> doors = new List<(string, Transform, TextMeshPro)>
            {
                (BakeryArea.k_Id, door.transform, sign),
                (FarmArea.k_Id, farmDoor.transform, farmSign),
                (FishingArea.k_Id, fishingDoor.transform, fishingSign),
                (RestaurantArea.k_Id, restaurantDoor.transform, restaurantSign),
            };
            SpriteRenderer stairs = Renderer(root.transform, "Stairs", AssetDatabase.LoadAssetAtPath<Sprite>(k_PlazaDir + "stairs.png"), Vector3.zero, k_ArchOrder);
            WombatView wombat = BakeWombat(root.transform, Vector3.zero);
            // 설계 29: 웜뱃 석상(분수 자리, 발끝으로 깊이 정렬). 크기는 그림 칸 수로(2026-09-30 처음의 1.5배, 스케일 1)
            SpriteRenderer statue = Renderer(root.transform, "Statue", AssetDatabase.LoadAssetAtPath<Sprite>(k_PlazaDir + "statue.png"), Vector3.zero, 0);
            statue.spriteSortPoint = SpriteSortPoint.Pivot;

            PlazaView view = root.AddComponent<PlazaView>();
            Set(view, "m_burrow", burrow);
            Set(view, "m_digTagPrefab", digTag);
            SetBurrowTextures(view);
            // 설계 65 냇물은 광장 전용 물결에 기존 흙 면과 둑을 조합한다.
            SetArray(view, "m_waterTiles", WaterTiles.Select(tile => AssetDatabase.LoadAssetAtPath<Texture2D>(k_PlazaDir + tile + ".png")).ToArray());
            Set(view, "m_streamFace", AssetDatabase.LoadAssetAtPath<Texture2D>(k_FishingDir + "stream_face.png"));
            SetArray(view, "m_damSprites", new[] { "dam_3", "dam_2", "dam_1" }.Select(name => AssetDatabase.LoadAssetAtPath<Sprite>(k_FishingDir + name + ".png")).ToArray());
            SetVillageArt(view);
            SerializedObject so = new SerializedObject(view);
            SerializedProperty doorArts = so.FindProperty("m_doors");
            doorArts.arraySize = doors.Count;

            for (int i = 0; i < doors.Count; i++)
            {
                SerializedProperty art = doorArts.GetArrayElementAtIndex(i);
                art.FindPropertyRelative("To").stringValue = doors[i].to;
                art.FindPropertyRelative("Root").objectReferenceValue = doors[i].root;
                art.FindPropertyRelative("Sign").objectReferenceValue = doors[i].sign;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            Set(view, "m_stairs", stairs.transform);
            Set(view, "m_wombat", wombat);
            Set(view, "m_statue", statue.transform);
            Set(view, "m_popupPrefab", AssetDatabase.LoadAssetAtPath<CoinPopup>(k_CoinPrefabPath));
            // 설계 37: 똥은 빵집과 같은 그림
            Set(view, "m_poopPrefab", poop);
            SetArray(view, "m_poopFrames", Frames("poop", "_0", "_1"));
            Set(view, "m_tagPrefab", digTag);
            PlazaVisitorSpawner spawner = root.AddComponent<PlazaVisitorSpawner>();
            Set(spawner, "m_prefab", customer);
            Save(root, view, "Plaza");
        }

        // 광장 문 간판(판자 + 글). x = 문 가운데에서 간판 가운데까지
        static TextMeshPro DoorSign(Transform door, float x)
        {
            Renderer(door, "Sign", AssetDatabase.LoadAssetAtPath<Sprite>(k_PlazaDir + "sign.png"), new Vector3(x, k_SignHeight, 0f), k_ArchOrder + 1);
            TextMeshPro text = WorldText(door, "SignText", new Vector3(x, k_SignHeight, 0f), k_ArchOrder + 2);
            text.rectTransform.sizeDelta = new Vector2(1f, 0.35f);
            text.color = new Color32(0xF4, 0xDF, 0xBF, 255);
            return text;
        }

        // 설계 27: 밭 칸 하나. 갈아 놓은 흙판(칸 안쪽 몸통 + 테두리, 갈기 전엔 숨김) + 작물 줄 셋(SortingGroup 없이 저마다 발끝으로 깊이 정렬) + 농사 타이머 · 다 익음 표시(칸 윗변 위) · 빈 밭 화살표(칸 가운데)
        static PlotView BakePlot()
        {
            GameObject go = new GameObject("Plot");
            SpriteRenderer body = Renderer(go.transform, "Body", AssetDatabase.LoadAssetAtPath<Sprite>(k_FarmDir + "plot.png"), Vector3.zero, k_FieldOrder);
            // 설계 28: 거름 준 밭의 알갱이(흙판 바로 위, 아치 아래)
            SpriteRenderer manure = Renderer(go.transform, "Manure", AssetDatabase.LoadAssetAtPath<Sprite>(k_FarmDir + "plot_manure.png"), Vector3.zero, k_FieldOrder + 1);
            manure.enabled = false;
            SpriteRenderer[] crops = new SpriteRenderer[k_CropOffsets.Length];

            for (int i = 0; i < crops.Length; i++)
            {
                crops[i] = Renderer(go.transform, "Crop" + i, null, k_CropOffsets[i], 0);
            }

            Sprite[] timerFrames = new Sprite[k_TimerFrames];

            for (int i = 0; i < k_TimerFrames; i++)
            {
                timerFrames[i] = AssetDatabase.LoadAssetAtPath<Sprite>(k_FarmDir + FarmTimerFrame(i) + ".png");
            }

            SpriteRenderer timer = Renderer(go.transform, "Timer", timerFrames[0], new Vector3(0f, k_PlotMarkHeight, 0f), k_PlotMarkOrder);
            timer.enabled = false;
            SpriteRenderer readyMark = Renderer(go.transform, "ReadyMark", AssetDatabase.LoadAssetAtPath<Sprite>(k_CropDir + "Ready/wheat.png"), new Vector3(0f, k_PlotMarkHeight, 0f), k_PlotMarkOrder);
            readyMark.enabled = false;
            SpriteRenderer emptyMark = Renderer(go.transform, "EmptyMark", Load("oven_empty_mark"), new Vector3(0f, k_PlotEmptyMarkHeight, 0f), k_PlotEmptyMarkOrder);
            // 무럭무럭: 익은 밭 이삭 위 반짝임 둘(번갈아 쓴다, 자리는 실행 중)
            Sprite[] sparkleFrames = SparkleFrames();
            SpriteRenderer[] sparkles = new SpriteRenderer[2];

            for (int i = 0; i < sparkles.Length; i++)
            {
                sparkles[i] = Renderer(go.transform, "Sparkle" + i, sparkleFrames[0], Vector3.zero, k_PlotMarkOrder);
                sparkles[i].enabled = false;
            }

            PlotView view = go.AddComponent<PlotView>();
            Set(view, "m_body", body);
            Set(view, "m_manure", manure);
            SetArray(view, "m_crops", crops);
            Set(view, "m_timer", timer);
            SetArray(view, "m_timerFrames", timerFrames);
            Set(view, "m_readyMark", readyMark);
            Set(view, "m_emptyMark", emptyMark);
            SetArray(view, "m_sparkles", sparkles);
            SetArray(view, "m_sparkleFrames", sparkleFrames);
            return Save(go, view, "Plot");
        }

        // 설계 25 → 27: 농장 굴. 굴 그림·구멍 아치·밭 칸은 실행 중 FarmView가 Core 배치(FarmLayout)대로 놓는다. 파기 표식은 빵집과 같은 프리팹.
        // 설계 39: 2층부터 위 구멍은 아트방 A 「흙 계단」(stairs_up), 내려가는 계단은 아트방 B3(바닥에 뚫린 흙 계단 구멍, 계단 굴 윗변에 선다)
        static void BakeFarm(PlotView plot, MarkerView digTag, SpriteAnimator poop, VisitorView customer)
        {
            GameObject root = new GameObject("Farm");
            SpriteRenderer backdrop = Renderer(root.transform, "Backdrop", Load("wall_tile"), new Vector3(-k_BackdropHalf, k_BackdropHalf, 0f), k_BackdropOrder);
            backdrop.drawMode = SpriteDrawMode.Tiled;
            backdrop.tileMode = SpriteTileMode.Continuous;
            backdrop.size = new Vector2(k_BackdropHalf * 2f, k_BackdropHalf * 2f);
            SpriteRenderer burrow = Renderer(root.transform, "Burrow", null, Vector3.zero, k_BurrowOrder);
            SpriteRenderer arch = Renderer(root.transform, "Arch", Load("arch"), Vector3.zero, k_ArchOrder);
            Sprite stairs = AssetDatabase.LoadAssetAtPath<Sprite>(k_FarmDir + "stairs_up.png");
            SpriteRenderer stairsDown = Renderer(root.transform, "StairsDown", AssetDatabase.LoadAssetAtPath<Sprite>(k_FarmDir + "stairs_down.png"), Vector3.zero, k_ArchOrder);
            stairsDown.gameObject.SetActive(false);
            GameObject props = Child(root.transform, "EntranceProps", Vector3.zero);

            for (int i = 0; i < k_FarmProps.Length; i++)
            {
                SpriteRenderer prop = Renderer(props.transform, k_FarmProps[i], AssetDatabase.LoadAssetAtPath<Sprite>(k_FarmDir + k_FarmProps[i] + ".png"), k_FarmPropOffsets[i], 0);
                prop.spriteSortPoint = SpriteSortPoint.Pivot;
            }
            WombatView wombat = BakeWombat(root.transform, Vector3.zero);

            FarmView view = root.AddComponent<FarmView>();
            Set(view, "m_burrow", burrow);
            SetEarths(view);
            Set(view, "m_arch", arch.transform);
            Set(view, "m_backdrop", backdrop);
            Set(view, "m_stairsUp", stairs);
            Set(view, "m_stairsDown", stairsDown);
            Set(view, "m_entranceProps", props.transform);
            Set(view, "m_plotPrefab", plot);
            Set(view, "m_digTagPrefab", digTag);
            Set(view, "m_popupPrefab", AssetDatabase.LoadAssetAtPath<CoinPopup>(k_CoinPrefabPath));
            Set(view, "m_poopPrefab", poop);
            SetArray(view, "m_poopFrames", Frames("poop", "_0", "_1"));
            Set(view, "m_clerkPrefab", customer);
            Set(view, "m_wombat", wombat);
            Save(root, view, "Farm");
        }

        // 설계 52 · 61 낚시터: 굴 그림 · 호수(물결 타일, 섬 뭍 밖 전부) · 둑 띠 · 다리 · 손에 든 대 · 찌 · 줄은 실행 중 FishingView가 Core대로 그린다
        static void BakeFishing(MarkerView digTag, SpriteAnimator poop, VisitorView customer)
        {
            GameObject root = new GameObject("Fishing");
            SpriteRenderer backdrop = Renderer(root.transform, "Backdrop", Load("wall_tile"), new Vector3(-k_BackdropHalf, k_BackdropHalf, 0f), k_BackdropOrder);
            backdrop.drawMode = SpriteDrawMode.Tiled;
            backdrop.tileMode = SpriteTileMode.Continuous;
            // 오른쪽 끝 등불섬 아래쪽에서도 카메라 여백에 흙이 이어진다.
            backdrop.size = new Vector2(k_BackdropHalf * 3f, k_BackdropHalf * 2f);
            SpriteRenderer burrow = Renderer(root.transform, "Burrow", null, Vector3.zero, k_BurrowOrder);
            SpriteRenderer arch = Renderer(root.transform, "Arch", Load("arch"), Vector3.zero, k_ArchOrder);
            WombatView wombat = BakeWombat(root.transform, Vector3.zero);

            FishingView view = root.AddComponent<FishingView>();
            Set(view, "m_burrow", burrow);
            SetBurrowTextures(view);
            SetArray(view, "m_waterTiles", WaterTiles.Select(tile => AssetDatabase.LoadAssetAtPath<Texture2D>(k_FishingDir + tile + ".png")).ToArray());
            Set(view, "m_streamFace", AssetDatabase.LoadAssetAtPath<Texture2D>(k_FishingDir + "stream_face.png"));
            Set(view, "m_seat", AssetDatabase.LoadAssetAtPath<Sprite>(k_FishingDir + "seat.png"));
            Set(view, "m_bridge", AssetDatabase.LoadAssetAtPath<Sprite>(k_FishingDir + "bridge.png"));
            Set(view, "m_bridgeSide", AssetDatabase.LoadAssetAtPath<Sprite>(k_FishingDir + "bridge_side.png"));
            Set(view, "m_crate", AssetDatabase.LoadAssetAtPath<Sprite>(k_FishingDir + "crate.png"));
            SetArray(view, "m_debris", System.IO.Directory.GetFiles(k_FishingDir, "debris_*.png").OrderBy(path => path).Select(path => AssetDatabase.LoadAssetAtPath<Sprite>(path.Replace('\\', '/'))).ToArray());
            SetArray(view, "m_fishSwim", FishSwims.Select(fish => AssetDatabase.LoadAssetAtPath<Sprite>(k_FishingDir + fish + ".png")).ToArray());
            SetArray(view, "m_bobber", new[] { AssetDatabase.LoadAssetAtPath<Sprite>(k_FishingDir + "bobber_0.png"), AssetDatabase.LoadAssetAtPath<Sprite>(k_FishingDir + "bobber_1.png") });
            SetArray(view, "m_reelGauge", Enumerable.Range(0, k_ReelFrames).Select(i => AssetDatabase.LoadAssetAtPath<Sprite>(k_FishingDir + ReelFrame(i) + ".png")).ToArray());
            SetArray(view, "m_rods", RodGrips.Select(rod => AssetDatabase.LoadAssetAtPath<Sprite>(k_FishingDir + rod.Name + ".png")).ToArray());
            Set(view, "m_arch", arch.transform);
            Set(view, "m_bank", AssetDatabase.LoadAssetAtPath<Sprite>(k_FishingDir + "bank.png"));
            SetArray(view, "m_bankStrips", DecorFiles().Where(path => path.Contains("/bankstrip_")).Select(path => AssetDatabase.LoadAssetAtPath<Sprite>(path)).ToArray());
            SetArray(view, "m_props", DecorFiles()
                .Where(path => !path.EndsWith("/bank.png") && !path.Contains("/bankstrip_"))
                .Concat(new[] { k_PlazaDir + "spring_head.png", k_DecorDir + "lamp_lantern.png" })
                .Select(path => AssetDatabase.LoadAssetAtPath<Sprite>(path)).ToArray());
            SetArray(view, "m_whirlFrames", Enumerable.Range(0, 4)
                .Select(i => AssetDatabase.LoadAssetAtPath<Sprite>($"{k_FishingDir}whirl_{i}.png")).ToArray());
            SetArray(view, "m_steamFrames", Frames("smoke_white", SmokeSuffixes()));
            Set(view, "m_lightOval", AssetDatabase.LoadAssetAtPath<Sprite>(k_ShadowPath));
            SetArray(view, "m_sparkleFrames", SparkleFrames());
            Set(view, "m_tagPrefab", digTag);
            Set(view, "m_popupPrefab", AssetDatabase.LoadAssetAtPath<CoinPopup>(k_CoinPrefabPath));
            Set(view, "m_poopPrefab", poop);
            SetArray(view, "m_poopFrames", Frames("poop", "_0", "_1"));
            Set(view, "m_clerkPrefab", customer);
            Set(view, "m_wombat", wombat);
            Save(root, view, "Fishing");
        }

        // 설계 47: 횟집. 굴 그림 · 사물 · 손님은 실행 중 RestaurantView가 Core 배치대로 그린다(수조 · 도마 · 탁자 · 접시는 아트방 그림)
        static void BakeRestaurant(MarkerView digTag, SpriteAnimator poop, VisitorView customer)
        {
            GameObject root = new GameObject("Restaurant");
            SpriteRenderer backdrop = Renderer(root.transform, "Backdrop", Load("wall_tile"), new Vector3(-k_BackdropHalf, k_BackdropHalf, 0f), k_BackdropOrder);
            backdrop.drawMode = SpriteDrawMode.Tiled;
            backdrop.tileMode = SpriteTileMode.Continuous;
            backdrop.size = new Vector2(k_BackdropHalf * 2f, k_BackdropHalf * 2f);
            SpriteRenderer burrow = Renderer(root.transform, "Burrow", null, Vector3.zero, k_BurrowOrder);
            SpriteRenderer arch = Renderer(root.transform, "Arch", Load("arch"), new Vector3(0f, -BurrowShape.k_EntranceFloorTop / BurrowShape.k_PixelsPerUnit, 0f), k_ArchOrder);
            WombatView wombat = BakeWombat(root.transform, Vector3.zero);
            Sprite[] timerFrames = new Sprite[k_TimerFrames];

            for (int i = 0; i < k_TimerFrames; i++)
            {
                timerFrames[i] = Load(CounterTimerFrame(i));
            }

            Renderer(root.transform, "EvaluationBoard", Load("bakery_prop_chalkboard"), k_BakeryPropOffsets[2], 0);
            RestaurantView view = root.AddComponent<RestaurantView>();
            Set(view, "m_burrow", burrow);
            SetBurrowTextures(view);
            Set(view, "m_arch", arch.transform);
            Set(view, "m_wombat", wombat);
            Set(view, "m_visitorPrefab", customer);
            Set(view, "m_digTagPrefab", digTag);
            Set(view, "m_poopPrefab", poop);
            SetArray(view, "m_poopFrames", Frames("poop", "_0", "_1"));
            Set(view, "m_popupPrefab", AssetDatabase.LoadAssetAtPath<CoinPopup>(k_CoinPrefabPath));
            Set(view, "m_tankSprite", AssetDatabase.LoadAssetAtPath<Sprite>(k_RestaurantDir + "tank.png"));
            Set(view, "m_boardSprite", AssetDatabase.LoadAssetAtPath<Sprite>(k_RestaurantDir + "board.png"));
            Set(view, "m_tableSprite", AssetDatabase.LoadAssetAtPath<Sprite>(k_RestaurantDir + "table.png"));
            SetArray(view, "m_timerFrames", timerFrames);
            SetArray(view, "m_fishSwim", FishSwims.Select(fish => AssetDatabase.LoadAssetAtPath<Sprite>(k_FishingDir + fish + ".png")).ToArray());
            Save(root, view, "Restaurant");
        }

        // 설계 39: 농장 층 재료 묶음 — [0] 빵집과 같은 흙(Shop), [1] 붉은 흙(Farm/*_red)
        static void SetEarths(Object view)
        {
            string[][] earths = { new[] { k_SpriteDir, "" }, new[] { k_FarmDir, "_red" } };
            SerializedObject so = new SerializedObject(view);
            SerializedProperty array = so.FindProperty("m_earths");
            array.arraySize = earths.Length;

            for (int i = 0; i < earths.Length; i++)
            {
                SerializedProperty earth = array.GetArrayElementAtIndex(i);
                string dir = earths[i][0], suffix = earths[i][1];
                earth.FindPropertyRelative("Floor").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "floor_tile" + suffix + ".png");
                earth.FindPropertyRelative("Wall").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "wall_tile" + suffix + ".png");
                earth.FindPropertyRelative("Face").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Texture2D>(dir + "wall_face" + suffix + ".png");
                earth.FindPropertyRelative("Backdrop").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(dir + "wall_tile" + suffix + ".png");
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetBurrowTextures(Object view)
        {
            Set(view, "m_floorTile", AssetDatabase.LoadAssetAtPath<Texture2D>(k_SpriteDir + "floor_tile.png"));
            Set(view, "m_wallTile", AssetDatabase.LoadAssetAtPath<Texture2D>(k_SpriteDir + "wall_tile.png"));
            Set(view, "m_wallFace", AssetDatabase.LoadAssetAtPath<Texture2D>(k_SpriteDir + "wall_face.png"));
        }

        // ---------- 공용 ----------

        static GameObject Child(Transform parent, string name, Vector3 position)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            return go;
        }

        static SpriteRenderer Renderer(Transform parent, string name, Sprite sprite, Vector3 position, int order)
        {
            SpriteRenderer r = Child(parent, name, position).AddComponent<SpriteRenderer>();
            r.sprite = sprite;
            r.sortingOrder = order;
            return r;
        }

        // 발밑 그림자(웜뱃·손님 공용): 발끝 가운데, 몸 뒤. 흰 그림을 검정 35%로. 손님은 이 알파에 투명도를 곱한다
        static SpriteRenderer Shadow(Transform parent)
        {
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(k_ShadowPath);
            SpriteRenderer shadow = Renderer(parent, "Shadow", sprite, Vector3.zero, k_ShadowOrder);
            shadow.color = new Color(0f, 0f, 0f, 0.35f);
            return shadow;
        }

        // 비용 태그(크림 알약 바탕·진갈색 글자 9px — UI 규칙 4장 패널·글자색, 월드 스프라이트 PPU 40 = 1px가 한 칸)
        static (SpriteRenderer, TextMeshPro) Tag(Transform parent, float y)
        {
            GameObject tag = Child(parent, "Tag", new Vector3(0f, y, 0f));
            SpriteRenderer bg = Renderer(tag.transform, "Bg", AssetDatabase.LoadAssetAtPath<Sprite>(k_SpriteDir + "tag_cost.png"), Vector3.zero, k_MarkerOrder + 3);
            bg.drawMode = SpriteDrawMode.Sliced;
            bg.size = new Vector2(2.1f, 0.35f);
            TextMeshPro text = WorldText(tag.transform, "Text", Vector3.zero, k_MarkerOrder + 4);
            text.rectTransform.sizeDelta = new Vector2(2.1f, 0.35f);
            text.fontSize = 2.75f;
            text.color = new Color32(0x2E, 0x23, 0x20, 255);
            return (bg, text);
        }

        static TextMeshPro WorldText(Transform parent, string name, Vector3 position, int order)
        {
            GameObject go = Child(parent, name, position);
            TextMeshPro text = go.AddComponent<TextMeshPro>();
            text.rectTransform.sizeDelta = new Vector2(2f, 0.6f);
            text.font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(k_FontPath);
            text.fontSize = 2.75f;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Overflow;
            text.color = new Color(0.23f, 0.14f, 0.09f);
            text.sortingOrder = order;
            text.text = "-";
            return text;
        }

        static T Save<T>(GameObject root, T component, string name) where T : Component
        {
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, k_PrefabDir + name + ".prefab");
            Object.DestroyImmediate(root);
            return prefab.GetComponent<T>();
        }

        static void Set(Object target, string field, Object value)
        {
            SerializedObject so = new SerializedObject(target);
            so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static string CounterTimerFrame(int i)
        {
            return "counter_timer_c_" + i.ToString("00");
        }

        // 둑 띠(bank.png · 섬마다 다른 띠 bankstrip_<이름>.png) · 둑 소품(bank_<이름>.png) · 물 소품(water_<이름>.png, 물결 타일 water_tile_*은 굴 재료라 뺀다)
        static string[] DecorFiles()
        {
            return System.IO.Directory.GetFiles(k_FishingDir, "bank*.png").Concat(System.IO.Directory.GetFiles(k_FishingDir, "water_*.png"))
                .Select(path => path.Replace('\\', '/')).Where(path => !path.Contains("/water_tile_")).OrderBy(path => path).ToArray();
        }

        static string ReelFrame(int i)
        {
            return "reel_gauge_" + i.ToString("00");
        }

        static string TimerFrame(int i)
        {
            return "oven_timer_" + i.ToString("00");
        }

        static string FarmTimerFrame(int i)
        {
            return "farm_timer_" + i.ToString("00");
        }

        private static Sprite[] SparkleFrames()
        {
            return Enumerable.Range(0, 2)
                .Select(i => AssetDatabase.LoadAssetAtPath<Sprite>($"{k_FarmDir}farm_sparkle_{i}.png")).ToArray();
        }

        // 연기 12프레임 이름 뒤붙이(_00~_11)
        static string[] SmokeSuffixes()
        {
            string[] suffixes = new string[k_SmokeFrames];

            for (int i = 0; i < k_SmokeFrames; i++)
            {
                suffixes[i] = "_" + i.ToString("00");
            }

            return suffixes;
        }

        static System.Collections.Generic.IEnumerable<string> FxFrames()
        {
            foreach (string oven in new[] { "oven_fire", "oven_2_fire" })
            {
                for (int i = 0; i < 4; i++)
                {
                    yield return oven + "_" + i;
                }
            }

            foreach (string smoke in new[] { "smoke_gray", "smoke_white" })
            {
                foreach (string suffix in SmokeSuffixes())
                {
                    yield return smoke + suffix;
                }
            }
        }

        static Sprite[] Frames(string name, params string[] suffixes)
        {
            return System.Array.ConvertAll(suffixes, suffix => Load(name + suffix));
        }

        static void SetArray(Object target, string field, Object[] values)
        {
            SerializedObject so = new SerializedObject(target);
            SerializedProperty array = so.FindProperty(field);
            array.arraySize = values.Length;

            for (int i = 0; i < values.Length; i++)
            {
                array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
