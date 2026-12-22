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
