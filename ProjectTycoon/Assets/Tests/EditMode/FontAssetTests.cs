using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using ZooTycoon.Core;

namespace ZooTycoon.Tests
{
    // 폰트가 깨지지 않게(2026-09-24): 갈무리 폰트 에셋은 정적 아틀라스이고 화면에 나올 수 있는 글자를 모두 갖는다.
    // 실패하면 문구에 새 글자가 생긴 것: 메뉴 ZooTycoon/Bake/Fonts로 다시 굽는다
    public sealed class FontAssetTests
    {
        [Test]
        public void Room_EveryFurnitureSpriteLoads()
        {
            foreach (FurnitureData item in TestTables.Load().Get<VillageTable>(VillageTable.k_Main).Furniture)
            {
                Assert.That(Resources.Load<Sprite>(item.Sprite), Is.Not.Null, item.Id);
            }
        }

        [Test]
        public void Neighborhood_LaneSpritesLoadWithPixelSettings()
        {
            foreach (string id in new[] { "Neighborhood/meadow_home", "Neighborhood/hill_home",
                         "Neighborhood/pine", "Riverside/iris", "Decor/fountain_stone_0",
                         "Decor/fountain_stone_1", "Decor/fountain_stone_2", "Decor/fountain_stone_3" })
            {
                Sprite sprite = Resources.Load<Sprite>("Sprites/" + id);
                Assert.That(sprite, Is.Not.Null, id);
                Assert.That(sprite.texture.filterMode, Is.EqualTo(FilterMode.Point), id);
                Assert.That(sprite.pixelsPerUnit, Is.EqualTo(80f), id);
            }
        }

        [Test]
        public void Orchard_EntranceSpritesStandOnGroundAtWorldScale()
        {
            foreach (string name in new[] { "orchard_wall", "orchard_tree", "orchard_glass",
                         "orchard_knot_creek", "orchard_knot_hill", "orchard_sapling",
                         "cafe_chair", "cafe_badge", "cafe_shelter", "cafe_sketch", "cafe_rain", "cafe_splash",
                         "orchard_gift", "orchard_window_a", "orchard_window_b", "orchard_window_c",
                         "orchard_basket", "orchard_juice", "orchard_strawberry", "orchard_stall",
                         "orchard_fruit_crown", "orchard_fruit_scion", "orchard_fruit", "orchard_fruit_leaf" })
            {
                Sprite sprite = Resources.Load<Sprite>("Sprites/Stories/" + name);
                Assert.That(sprite, Is.Not.Null, name);
                Assert.That(sprite.texture.filterMode, Is.EqualTo(FilterMode.Point), name);
                Assert.That(sprite.pixelsPerUnit, Is.EqualTo(80f), name);
                Assert.That(sprite.pivot, Is.EqualTo(new Vector2(sprite.rect.width / 2f, 0f)), name);
            }
        }

        [Test]
        public void Plaza_RuneFitsStatueAndDeliveryArtUsesWorldPixels()
        {
            Sprite statue = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/World/Plaza/statue.png");
            Sprite rune = Resources.Load<Sprite>("Sprites/Relics/statue_rune");
            Assert.That(rune, Is.Not.Null);
            Assert.That(rune.rect.size, Is.EqualTo(statue.rect.size));
            Assert.That(rune.pivot, Is.EqualTo(statue.pivot));
            foreach (string name in new[] { "Relics/statue_rune", "Interiors/cart", "Interiors/cart_back", "Interiors/cart_load" })
            {
                Sprite sprite = Resources.Load<Sprite>("Sprites/" + name);
                Assert.That(sprite, Is.Not.Null, name);
                Assert.That(sprite.texture.filterMode, Is.EqualTo(FilterMode.Point), name);
                Assert.That(sprite.pixelsPerUnit, Is.EqualTo(statue.pixelsPerUnit), name);
                Assert.That(sprite.pivot.y, Is.Zero, name);
            }
        }

        [Test]
        public void Fishing_ReleaseAndReelHaveMatchingButtonSizes()
        {
            Sprite reel = Resources.Load<Sprite>("Sprites/Actions/reel");
            Sprite release = Resources.Load<Sprite>("Sprites/Actions/release");
            Assert.That(release, Is.Not.Null);
            Assert.That(release, Is.Not.SameAs(reel));
            Assert.That(release.pixelsPerUnit, Is.EqualTo(reel.pixelsPerUnit));
            Assert.That(release.rect.size, Is.EqualTo(reel.rect.size));
            Assert.That(release.texture.filterMode, Is.EqualTo(FilterMode.Point));
        }

        [TestCase("World/Fishing/seat", "Riverside/seat_preview")]
        [TestCase("UI/joystick_base", "Controls/joystick_idle")]
        [TestCase("UI/icon_star", "Controls/star_empty")]
        public void AlternateSprite_KeepsSizeAndPivot(string original, string alternate)
        {
            Sprite active = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/" + original + ".png");
            Sprite inactive = Resources.Load<Sprite>("Sprites/" + alternate);
            Assert.That(active, Is.Not.Null);
            Assert.That(inactive, Is.Not.Null);
            Assert.That(inactive.rect.size, Is.EqualTo(active.rect.size));
            Assert.That(inactive.pivot, Is.EqualTo(active.pivot));
            Assert.That(inactive.pixelsPerUnit, Is.EqualTo(active.pixelsPerUnit));
            Assert.That(inactive.texture.filterMode, Is.EqualTo(FilterMode.Point));
        }

        [Test]
        public void PlazaPrefab_HasEveryResidentGift()
        {
            GameObject plaza = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Bakery/Plaza.prefab");
            using SerializedObject view = new SerializedObject(plaza.GetComponent("PlazaView"));
            SerializedProperty gifts = view.FindProperty("m_gifts");
            var names = new System.Collections.Generic.HashSet<string>();
            for (int i = 0; i < gifts.arraySize; i++)
            {
                Sprite gift = (Sprite)gifts.GetArrayElementAtIndex(i).objectReferenceValue;
                Assert.That(gift, Is.Not.Null);
                names.Add(gift.name);
            }

            foreach (NeighborData neighbor in TestTables.Load().Get<VillageTable>(VillageTable.k_Main).Neighbors)
            {
                Assert.That(names, Does.Contain(neighbor.WishSprite), neighbor.Id);
            }
        }

        [Test]
        public void Waymarks_EveryDestinationHasPixelArt()
        {
            foreach (string id in new[] { FarmArea.k_Id, BakeryArea.k_Id, FishingArea.k_Id, RestaurantArea.k_Id,
                         "merchant", "tasks", "plaza", "village", "hill", "book", "post" })
            {
                Sprite sign = Resources.Load<Sprite>("Sprites/Waymarks/" + id);
                Assert.That(sign, Is.Not.Null, id);
                Assert.That(sign.texture.filterMode, Is.EqualTo(FilterMode.Point), id);
                Assert.That(sign.pixelsPerUnit, Is.EqualTo(80f), id);
                Assert.That(sign.pivot.y, Is.Zero, id);
            }
        }

        [TestCase("Galmuri9", 36)]
        [TestCase("Galmuri11-Bold", 44)]
        public void Galmuri_IsStatic_AndHasEveryScreenCharacter(string name, int size)
        {
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>($"Assets/Fonts/Galmuri/{name}.asset");
            string missing = string.Empty;

            foreach (char c in Texts.Characters(TestTables.Load()))
            {
                if (!font.HasCharacter(c))
                {
                    missing += c;
                }
            }

            Assert.That(font.atlasPopulationMode, Is.EqualTo(AtlasPopulationMode.Static));
            Assert.That(missing, Is.Empty);
            Assert.That(font.atlasTexture.filterMode, Is.EqualTo(FilterMode.Point));
            float step = size * font.faceInfo.scale / font.faceInfo.pointSize;
            Assert.That(step, Is.EqualTo(3f).Within(0.001f));
            Assert.That((font.faceInfo.ascentLine - font.faceInfo.descentLine) * step, Is.LessThanOrEqualTo(size));
        }

        // UI 규칙 1장 10(2026-09-30): UI 글자는 굵은 11(44)과 보통 9(36) 두 벌뿐이다. 새 UI 프리팹도 여기서 걸린다
        // 예외는 곳 이름 띠 하나: 굵은 11의 2배(88, 2026-10-06 사용자 시안 B)
        [TestCase("DesktopView", "m_pause,m_hints,m_key,m_menu,m_resume,m_display,m_quit,m_title,m_controls,m_move")]
        [TestCase("EditModeView", "m_warning,m_reason,m_keep,m_keepText,m_store,m_storeText")]
        [TestCase("FishingNewsView", "m_close,m_dim,m_button")]
        [TestCase("LocationView", "m_band,m_mark,m_name")]
        public void GuidanceControls_AreWired(string view, string fields)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Resources/UI/{view}.prefab");
            using SerializedObject target = new SerializedObject(prefab.GetComponent(view));
            foreach (string field in fields.Split(','))
            {
                Assert.That(target.FindProperty(field).objectReferenceValue, Is.Not.Null, field);
            }
        }

        [Test]
        public void Desktop_ModalCloseTargetsExist()
        {
            string[] popups = { "ClerkPopup", "Evaluation", "FishingNews", "Inventory", "Mission", "Offline",
                "RelicCart", "RelicDrawResult", "Relic", "Statue", "Story", "ObjectSheet" };
            foreach (string name in popups)
            {
                GameObject view = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Resources/UI/{name}View.prefab");
                Transform dim = view.transform.Find(name == "ObjectSheet" ? "Dim" : "Popup/Dim");
                Assert.That(dim, Is.Not.Null, name);
                Assert.That(dim.GetComponent("Button"), Is.Not.Null, name);
            }
        }

        [Test]
        public void UiPrefabs_UseOnlyTheTwoUiFonts()
        {
            string wrong = string.Empty;

            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Resources/UI", "Assets/Prefabs/UI" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);

                foreach (TextMeshProUGUI text in AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponentsInChildren<TextMeshProUGUI>(true))
                {
                    string font = $"{text.font.name}/{text.fontSize}";

                    bool title = path.EndsWith("/LocationView.prefab") && font == "Galmuri11-Bold/88";

                    if (font != "Galmuri11-Bold/44" && font != "Galmuri9/36" && !title)
                    {
                        wrong += $"{path} {text.name} {font} · ";
                    }
                }
            }

            Assert.That(wrong, Is.Empty, "UI 글자는 Galmuri11-Bold 44(제목 · 이름 · 개수 · 이름표 · 값 · 버튼)나 Galmuri9 36(설명 · 안내)이어야 한다: .claude/rules/ui.md 1장 10번");
        }
    }
}
