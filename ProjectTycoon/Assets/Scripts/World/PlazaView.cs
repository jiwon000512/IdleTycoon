using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using GameKit.Audio;
using GameKit.Events;
using GameKit.Tables;
using ZooTycoon.Core;

namespace ZooTycoon.World
{
    // 설계 11 · 설계 18: 굴 밖 광장. 굴 그림은 빵집과 같은 BurrowPainter로 칠하고, 곳으로 가는 문(아치·간판, 빵집은 차양도, 설계 25 · 44)·지상 계단은 Core PlazaLayout이 정한 자리에 놓는다.
    // 장식은 Core PlazaArea.Decor를 객체 키로 맞춘다(놓이면 만들고 옮기면 옮기고 치우면 지운다). 웜뱃이 문 앞에 서면(대상이 문) 그 문이 한 번 튄다
    public sealed partial class PlazaView : MonoBehaviour, IAreaView
    {
        // 이전 광장 A의 글자 간판
        private const string k_SignPrefix = "sign_";
        // 설계 29 · 30: 석상에 빌 때 반짝 알갱이(거두기 덤과 같은 두 빛깔). 축복이 걸린 동안은 k_GlowSeconds마다 금빛 알갱이 몇 개
        private static readonly Color k_SparkLight = new Color32(0xFB, 0xF4, 0xE6, 255);
        private static readonly Color k_SparkGold = new Color32(0xF0, 0xD8, 0x90, 255);
        // 알갱이가 튀는 높이: 석상 그림 높이의 이 비율(머리 위쪽)
        private const float k_StatueSparkHeight = 0.88f;
        private const int k_SparkCount = 8;
        private const float k_SparkSpread = 1.6f;
        private const float k_SparkLift = 3.2f;
        private const float k_SparkGravity = 10f;
        private const float k_SparkSeconds = 0.5f;
        private const int k_SparkCells = 5;
        private const int k_SparkOrder = 1000;
        private const float k_GlowSeconds = 1.4f;
        private const int k_GlowCount = 3;
        private const float k_GlowSpread = 1.0f;
        private const float k_GlowLift = 1.8f;

        [Tooltip("굴 그림(실행 중 생성)")]
        [SerializeField] private SpriteRenderer m_burrow;
        [Tooltip("바닥·벽·윗벽 띠 재료(빵집과 같은 것)")]
        [SerializeField] private Texture2D m_floorTile;
        [SerializeField] private Texture2D m_wallTile;
        [SerializeField] private Texture2D m_wallFace;
        [Tooltip("설계 44: 곳으로 가는 문 그림(갈 곳 id마다 하나, PlazaConfigTable doors). 원점 = 구멍 밑변 가운데")]
        [SerializeField] private DoorArt[] m_doors;
        [Tooltip("설계 59 아트방 bakery-closed(사용자 A 판자 덧댐): 닫힌 빵집 문 아치. 없으면 어둡게 칠한다")]
        [SerializeField] private Sprite m_bakeryClosed;
        private Sprite m_bakeryArch;
        [Tooltip("설계 65 냇물: 물결 네 칸 · 물 안쪽 윗면 흙 면(낚시터 것) · 둑 그림(큰 것 → 작은 것, 맞을 때마다 다음 그림)")]
        [SerializeField] private Texture2D[] m_waterTiles;
        [SerializeField] private Texture2D m_streamFace;
        [SerializeField] private Sprite[] m_damSprites;
        [Tooltip("설계 64: 파기 표식(빵집 · 농장과 같은 것) · 새 칸이 밝아지는 초")]
        [SerializeField] private MarkerView m_digTagPrefab;
        [SerializeField] private float m_digSeconds = 0.6f;
        [Tooltip("지상 계단. 원점 = 띠 밑변 가운데")]
        [SerializeField] private Transform m_stairs;
        private OakEntrance m_oak;
        [SerializeField] private WombatView m_wombat;
        [Tooltip("설계 29: 웜뱃 석상(자리는 Core 석상 기준점)")]
        [SerializeField] private Transform m_statue;
        [Tooltip("설계 37: 거름 국자 코인 · 거름 「+N」 팝업(빵집과 같은 프리팹)")]
        [SerializeField] private CoinPopup m_popupPrefab;
        [Tooltip("설계 37: 웜뱃 똥 그림(빵집과 같은 프리팹 · 프레임)")]
        [SerializeField] private SpriteAnimator m_poopPrefab;
        [SerializeField] private Sprite[] m_poopFrames;
        [SerializeField] private float m_poopFrameRate = 2f;
        [Tooltip("설계 47: 닫힌 가게 문 앞 값 표식(파기 표식과 같은 조각)")]
        [SerializeField] private MarkerView m_tagPrefab;

        [Serializable]
        private struct DoorArt
        {
            public string To;
            public Transform Root;
            public TextMeshPro Sign;
        }

        // 설계 47: 닫힌 문 표식은 문 아래 바닥에서 이만큼 위(아치 앞), 닫힌 동안 아치 · 장식은 어둡게
        private const float k_GateTagRise = 0.9f;
        // 설계 65 냇물: 물은 굴 그림 바로 위(낚시터와 같은 순서) · 물결 한 칸 초 · 둑이 터진 뒤 물이 한 줄 내려가는 초 · 물보라
        private const int k_WaterOrder = -1985;
        // 얕은 냇물 위를 직접 걸어 둑에 붙어도 웜뱃의 얼굴은 가지 앞에 보인다.
        private const int k_DamOrder = -1;
        private const float k_WaterFrameSeconds = 0.35f;
        private const float k_FlowSeconds = 0.6f;
        private const int k_SplashCount = 14;
        private const float k_SplashSpread = 1.6f;
        private const float k_SplashLift = 3.5f;
        private const float k_SplashGravity = 12f;
        private const float k_SplashSeconds = 0.5f;
        private const int k_SplashCells = 5;
        private const int k_SplashOrder = 1000;
        private static readonly Color k_Splash = new Color32(184, 214, 220, 255);
        private static readonly Color k_Closed = new Color(0.45f, 0.45f, 0.45f, 1f);

        private readonly Dictionary<DecorationData, GameObject> m_decor = new Dictionary<DecorationData, GameObject>();
        private readonly Dictionary<ShopGateInteractable, MarkerView> m_gateTags = new Dictionary<ShopGateInteractable, MarkerView>();
        private PlazaArea m_plaza;
        private Color32[] m_shoreDetails;
        private TableSet m_tables;
        private FrameCache m_frames;
        private GhostView m_ghost;
        private bool m_editing;
        private IPlaced m_held;
        private IDisposable[] m_subscriptions;
        private PoopViews m_poopViews;
        private DigView m_dig;
        private Sprite m_square;
        private float m_glow;
        private SpriteRenderer m_rune;
        private SpriteRenderer m_water;
        private SpriteMask m_waterMask;
        private Sprite[] m_waterFrames = new Sprite[0];
        private SpriteRenderer m_dam;
        // 지금 물이 보이는 아랫변(터진 뒤 냇물 끝까지 내려간다)
        private float m_flowBottom;
        private Coroutine m_strike;

        // 설계 64: 굴을 팠다(카메라 경계를 다시 잰다)
        public event Action Expanded;

        public Vector3 Origin => transform.position;
        public Transform Wombat => m_wombat.transform;
        public WombatView WombatView => m_wombat;

        // 굴 그림 둘레 + 흙 한 칸(설계 64: 판 칸이 늘면 넓어진다)
        public Rect Bounds
        {
            get
            {
                NavRect b = m_plaza.Layout.Bounds;
                Vector3 origin = transform.position;
                float margin = m_plaza.Layout.LakeOpen ? 0.95f : 0f;
                return new Rect(origin.x + b.XMin - 1f, origin.y + b.YMin - 1f - margin, b.XMax - b.XMin + 2f, b.YMax - b.YMin + 2f + margin);
            }
        }

        public void Bind(PlazaArea plaza, EventBus bus, FrameCache frames, TableSet tables, DailyBoard missions)
        {
            m_plaza = plaza;
            if (plaza.Layout.StreamVillage)
            {
                m_shoreDetails = Resources.Load<Texture2D>("Sprites/Riverside/shore_details").GetPixels32();
                m_oak = new OakEntrance(transform, plaza.Layout.StairsFloor.X);
            }
            m_missions = missions;
            m_tables = tables;
            m_frames = frames;
            PlazaLayout layout = plaza.Layout;
            CellMetrics cells = layout.Cells;
            m_dig = new DigView(this, m_digTagPrefab, tables, plaza.Grid, cell => transform.position + new Vector3(cells.CellCenter(cell).X, cells.CellCenter(cell).Y, 0f),
                new Vector2(cells.CellWidth, cells.CellHeight), m_digSeconds, cell => !plaza.InShaft(cell));
            m_square = Fx.NewSquare();
            m_water = NewRenderer("Water", k_WaterOrder);
            m_water.maskInteraction = SpriteMaskInteraction.VisibleInsideMask;
            m_waterMask = new GameObject("WaterMask").AddComponent<SpriteMask>();
            m_waterMask.transform.SetParent(transform, false);
            m_waterMask.sprite = m_square;
            m_dam = NewRenderer("Dam", k_DamOrder);
            m_dam.spriteSortPoint = SpriteSortPoint.Pivot;
            m_flowBottom = layout.WaterBottom;
            Repaint();
            ShowDam();

            float wallBottom = -BurrowShape.k_EntranceFloorTop / BurrowShape.k_PixelsPerUnit;
            m_stairs.localPosition = new Vector3(layout.StairsFloor.X, wallBottom, 0f);

            // 설계 64: 문 그림은 그 주머니 뒷벽 띠 밑변에
            foreach (PlazaDoor door in layout.Doors)
            {
                DoorArt art = Art(door.To);
                art.Root.localPosition = new Vector3(door.Floor.X, door.WallBottom, 0f);
                if (!layout.StreamVillage)
                {
                    art.Sign.text = tables.Text(k_SignPrefix + door.To);
                    continue;
                }

                Vector3 center = art.Sign.transform.localPosition;
                art.Sign.gameObject.SetActive(false);
                if (door.To == BakeryArea.k_Id || door.To == FarmArea.k_Id)
                {
                    art.Root.Find("Sign").gameObject.SetActive(false);
                }
                Waymark(art.Root, door.To, center.x, center.y - 0.26f, art.Sign.sortingOrder);
            }

            ShowDoors();

            SetSign(plaza.Wombat.Worker.Wallet.Stars.Count(BakeryArea.k_Id));
            m_ghost = GhostView.Create(transform);
            m_statue.localPosition = new Vector3(plaza.Statue.Position.X, plaza.Statue.Position.Y, 0f);
            m_statue.gameObject.SetActive(plaza.StatueOpen);
            // 석상과 한 덩어리로 정렬해 앞을 지나는 손님 위에는 빛이 비치지 않는다.
            m_statue.gameObject.AddComponent<UnityEngine.Rendering.SortingGroup>();
            m_rune = Place(m_statue, Resources.Load<Sprite>("Sprites/Relics/statue_rune"), 0f, 0f, 1);
            m_rune.enabled = plaza.Statue.Blessing.Active != null;
            m_poopViews = new PoopViews(this, plaza, bus, m_poopPrefab, m_poopFrames, m_poopFrameRate, m_popupPrefab, tables, frames, p => transform.position + new Vector3(p.X, p.Y, 0f));
            Build();

            Sprite ripple = Resources.Load<Sprite>("Sprites/Landings/ripple");
            m_footRing = Place(transform, ripple, 0f, 0f, k_WaterOrder + 2);
            m_wake = Place(transform, ripple, 0f, 0f, k_WaterOrder + 2);
            m_wake.enabled = m_footRing.enabled = false;
            m_wombat.Bind(plaza, transform, frames, InOpenWater);
            m_subscriptions = new[]
            {
                bus.Subscribe<Events.TargetChanged>(Bus_TargetChanged),
                bus.Subscribe<Events.LayoutChanged>(Bus_LayoutChanged),
                bus.Subscribe<Events.BlessingChanged>(Bus_BlessingChanged),
                bus.Subscribe<Events.StarsChanged>(Bus_StarsChanged),
                bus.Subscribe<Events.Dug>(Bus_Dug),
                bus.Subscribe<Events.DamStruck>(Bus_DamStruck),
                bus.Subscribe<Events.AreaChanged>(Bus_AreaChanged),
                bus.Subscribe<Events.MissionsChanged>(_ => RefreshReward()),
            };
        }

        private SpriteRenderer NewRenderer(string name, int order)
        {
            SpriteRenderer renderer = new GameObject(name).AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(transform, false);
            renderer.sortingOrder = order;
            return renderer;
        }

        // 굴 모양은 Core가 계산해 둔 마스크(걷는 땅과 같은 것)를 칠한다
        private void Repaint()
        {
            BurrowShape.Result shape = m_plaza.Layout.Shape;
            Sprite old = m_burrow.sprite;
            m_burrow.sprite = BurrowPainter.Paint(shape, m_oak?.Floor ?? m_floorTile, m_oak?.Earth ?? m_wallTile, m_wallFace);
            m_burrow.transform.localPosition = new Vector3(shape.OriginX / BurrowShape.k_PixelsPerUnit, -shape.OriginY / BurrowShape.k_PixelsPerUnit, 0f);

            if (old != null)
            {
                Destroy(old.texture);
                Destroy(old);
            }

            // 냇물과 호수에 같은 물결을 잇고, 가리개(SetFlow)로 둑 아래가 차오르는 모습을 보인다.
            foreach (Sprite frame in m_waterFrames)
            {
                Destroy(frame.texture);
                Destroy(frame);
            }

            m_waterFrames = Array.ConvertAll(WaterPainter.Pixels(shape, m_plaza.Layout.InWater, new WaterPainter.Textures(m_waterTiles, m_streamFace), m_shoreDetails),
                pixels => BurrowPainter.ToSprite(pixels, shape.Width, shape.Height));
            m_water.transform.localPosition = m_burrow.transform.localPosition;
            m_water.sprite = m_waterFrames[0];
            BuildVillage();
            SetFlow(m_flowBottom);
        }

        // 물이 보이는 곳: 샘 위에서 bottom까지(가리개 네모)
        private void SetFlow(float bottom)
        {
            m_flowBottom = bottom;
            NavRect s = m_plaza.Layout.Stream;
            float top = s.YMax + 1f;
            float width = m_plaza.Layout.StreamVillage ? m_plaza.Layout.Cells.CellWidth * 2f : s.XMax - s.XMin;
            if (m_plaza.Layout.LakeOpen)
            {
                bottom -= 0.12f;
                ShowLake(bottom);
                // 남쪽 물가의 모래와 돌이 물결 가리개에 잘리지 않게 마지막에만 여백을 둔다.
                if (m_flowBottom <= m_plaza.Layout.WaterBottom)
                {
                    bottom -= 0.5f;
                }
            }
            m_waterMask.transform.localPosition = new Vector3(0f, (top + bottom) / 2f, 0f);
            m_waterMask.transform.localScale = new Vector3(width + 1f, top - bottom, 1f);
        }

        // 둑 그림: 냇물 끝에, 맞은 만큼 작은 그림. 굴길을 다 팠으면 없다
        private void ShowDam()
        {
            DamInteractable dam = m_plaza.Dam;
            m_dam.enabled = dam != null;

            if (dam != null)
            {
                m_dam.sprite = m_damSprites[Mathf.Min(dam.Hits, m_damSprites.Length - 1)];
                m_dam.transform.localPosition = new Vector3(dam.Position.X, dam.Position.Y, 0f);
            }
        }

        // Core는 즉시 비용과 칸을 확정한다. 화면에서는 앞발이 올라오는 프레임에 한 줄을 한 번만 연다.
        private void Bus_DamStruck(Events.DamStruck e)
        {
            if (!isActiveAndEnabled || e.Dam.Area != m_plaza)
            {
                return;
            }

            // 프레임이 느려 앞 타의 반동이 남아도 새 타격을 덮어쓰지 않게 한다.
            if (m_strike != null)
            {
                StopCoroutine(m_strike);
                m_dam.transform.localScale = Vector3.one;
            }

            m_strike = StartCoroutine(Struck(m_wombat.Dig(), e.Dam.Left <= 0));
        }

        private IEnumerator Struck(float delay, bool burst)
        {
            yield return new WaitForSeconds(delay);
            Vector3 at = m_dam.transform.position;
            SoundManager.Instance.Play(burst ? SoundTable.k_Thump : SoundTable.k_Dig);

            if (burst)
            {
                m_dam.enabled = false;
                Repaint();
                Expanded?.Invoke();
                StartCoroutine(Fx.Burst(transform, m_square, at, k_SplashCount, k_SplashSpread, k_SplashLift, k_SplashGravity, k_SplashSeconds, k_SplashCells, k_Splash, k_SplashOrder));
                yield return Flow();
            }
            else
            {
                ShowDam();
                m_dig.Clods(at);
                yield return Fx.Bounce(m_dam.transform);
            }
            m_strike = null;
        }

        // 새 둑에는 작은 물결만 남긴다. 마지막 줄에서는 다음 둑이 없다.
        private IEnumerator Flow()
        {
            float from = m_flowBottom;
            float to = m_plaza.Layout.WaterBottom;

            for (float t = 0f; t < k_FlowSeconds; t += Time.deltaTime)
            {
                SetFlow(Mathf.Lerp(from, to, t / k_FlowSeconds));
                yield return null;
            }

            SetFlow(to);
            ShowDam();

            if (m_plaza.Layout.LakeOpen)
            {
                Vector3 pool = m_fall.transform.position;
                StartCoroutine(Fx.Ripple(transform, m_square, pool, 1.35f, k_SplashSeconds, k_SplashCount, k_Splash, k_BankOrder + 1));
                StartCoroutine(Fx.Bounce(m_homeDoor));
            }
            if (m_dam.enabled)
            {
                Vector3 at = m_dam.transform.position + Vector3.up * m_dam.sprite.bounds.size.y;
                StartCoroutine(Fx.Ripple(transform, m_square, at, m_plaza.Layout.Stream.XMax, k_SplashSeconds, k_SplashCount, k_Splash, k_WaterOrder + 1));
            }
        }

        // 도중에 광장을 떠나면 늦은 효과음 없이 확정된 모습으로 맞춰 둔다.
        private void Bus_AreaChanged(Events.AreaChanged e)
        {
            if (e.Active == m_plaza || m_strike == null)
            {
                return;
            }

            StopCoroutine(m_strike);
            m_strike = null;
            m_dam.transform.localScale = Vector3.one;
            SetFlow(m_plaza.Layout.WaterBottom);
            Repaint();
            ShowDam();
        }

        // 설계 64: 굴 파기 연출 — 다시 칠하고 새 칸이 흙빛에서 밝아진다. 석상 주머니면 석상이 보인다
        private void Bus_Dug(Events.Dug e)
        {
            if (e.Grid != m_plaza.Grid)
            {
                return;
            }

            // 둑의 굴길 칸마다 바닥을 다시 칠하거나 흙을 튀기지 않는다.
            bool shaft = m_plaza.InShaft(e.Cell);
            if (shaft && m_strike != null)
            {
                return;
            }

            Repaint();
            if (shaft)
            {
                SetFlow(m_plaza.Layout.WaterBottom);
                ShowDam();
            }
            else
            {
                m_dig.Play(e.Cell, m_wombat.Dig());
            }

            m_statue.gameObject.SetActive(m_plaza.StatueOpen);
            ShowDoors();
            Expanded?.Invoke();
        }

        // 설계 64: 문 그림은 그 주머니를 판 뒤에만(2026-10-28 플레이: 안 판 주머니 문이 보였다)
        private void ShowDoors()
        {
            foreach (PlazaDoor door in m_plaza.Layout.Doors)
            {
                Art(door.To).Root.gameObject.SetActive(m_plaza.Grid.Contains(door.Cell));
            }
        }

        private DoorArt Art(string to)
        {
            return m_doors.First(door => door.To == to);
        }

        private void SetSign(int stars)
        {
            DoorArt bakery = Art(BakeryArea.k_Id);
            if (m_plaza.Layout.StreamVillage)
            {
                // 빵 그림 바로 위의 작은 판에 별점만 붙인다.
                Transform plate = bakery.Root.Find("Sign");
                Vector3 at = plate.localPosition;
                at.y = 1.05f;
                plate.localPosition = at;
                bakery.Sign.transform.localPosition = at;
                plate.gameObject.SetActive(stars > 0);
                bakery.Sign.gameObject.SetActive(stars > 0);
                bakery.Sign.text = m_tables.Format("sign_stars", string.Empty, stars).Trim();
                return;
            }

            string name = m_tables.Text(k_SignPrefix + BakeryArea.k_Id);
            bakery.Sign.text = stars > 0 ? m_tables.Format("sign_stars", name, stars) : name;
        }

        private void Bus_StarsChanged(Events.StarsChanged e)
        {
            if (e.Shop == BakeryArea.k_Id)
            {
                SetSign(e.Count);
                StartCoroutine(Fx.Bounce(Art(BakeryArea.k_Id).Sign.transform));
            }
        }

        public void ShowGhost(IPlacedKind kind, System.Numerics.Vector2 at, bool ok)
        {
            m_ghost.Show(m_frames.Get(kind.Icon)[0], transform.position + new Vector3(at.X, at.Y, 0f), ok);
        }

        public void HideGhost()
        {
            m_ghost.Hide();
        }

        // 편집 모드: 장식마다 도는 점선 외곽선 + 들어갈 때 한 번 톡 튄다
        public void SetEditing(bool editing)
        {
            m_editing = editing;
            RefreshBanks();
            RefreshOutlines();
            m_dig.Refresh(editing);

            if (!editing)
            {
                return;
            }

            foreach (GameObject go in m_decor.Values)
            {
                StartCoroutine(Fx.Bounce(go.transform));
            }
        }

        public void SetHeld(IPlaced held)
        {
            m_held = held;
            RefreshOutlines();
        }

        private void RefreshOutlines()
        {
            foreach (KeyValuePair<DecorationData, GameObject> pair in m_decor)
            {
                EditOutlineView outline = EditOutlineView.Attach(pair.Value.GetComponent<SpriteRenderer>());

                if (m_editing)
                {
                    outline.Show(pair.Key == m_held);
                }
                else
                {
                    outline.Hide();
                }
            }
        }

        private void OnDestroy()
        {
            if (m_subscriptions == null)
            {
                return;
            }

            foreach (IDisposable subscription in m_subscriptions)
            {
                subscription.Dispose();
            }

            foreach (Neighborhood neighborhood in m_neighborhoods)
            {
                neighborhood.Dispose();
            }

            m_poopViews.Dispose();
            foreach (Sprite frame in m_waterFrames)
            {
                Destroy(frame.texture);
                Destroy(frame);
            }
            Destroy(m_burrow.sprite.texture);
            Destroy(m_burrow.sprite);
            Destroy(m_square);
        }

        // 설계 47: 닫힌 가게 문 앞 표식(빵집 별이 모자라면 「★n 필요」, 닿았으면 「열기 값」). 열리면 지우고 아치를 밝힌다
        private void SyncGateTags()
        {
            foreach (ShopGateInteractable gate in m_plaza.Gates)
            {
                if (!m_gateTags.TryGetValue(gate, out MarkerView tag))
                {
                    tag = Instantiate(m_tagPrefab, transform);
                    tag.transform.localPosition = new Vector3(gate.Floor.X, gate.Floor.Y + k_GateTagRise, 0f);
                    m_gateTags[gate] = tag;

                    // 빵집 문은 어둡게 칠하는 대신 판자 덧댄 그림으로 막는다
                    if (gate.Shop.Id == BakeryArea.k_Id && m_bakeryClosed != null)
                    {
                        m_bakeryArch = Arch(gate.Shop.Id).sprite;
                        Arch(gate.Shop.Id).sprite = m_bakeryClosed;
                    }
                    else
                    {
                        Tint(Art(gate.Shop.Id).Root, k_Closed);
                    }
                }

                tag.Show(gate.Shop.GateLocked ? m_tables.Format("row_star_needed", gate.Shop.GateStar)
                    : gate.Shop.GateItem != null ? m_tables.Format("tag_open_item", m_tables.Get<ItemTable>(gate.Shop.GateItem).Name, gate.Shop.GateCount)
                    : m_tables.Format("tag_open_shop", gate.Shop.GateCost.ToString("0", System.Globalization.CultureInfo.InvariantCulture)));
                tag.gameObject.SetActive(m_plaza.Grid.Contains(m_plaza.Layout.DoorTo(gate.Shop.Id).Cell));
            }

            foreach (ShopGateInteractable gate in new List<ShopGateInteractable>(m_gateTags.Keys))
            {
                if (!m_plaza.Gates.Contains(gate))
                {
                    Destroy(m_gateTags[gate].gameObject);
                    m_gateTags.Remove(gate);
                    Transform door = Art(gate.Shop.Id).Root;

                    if (gate.Shop.Id == BakeryArea.k_Id && m_bakeryArch != null)
                    {
                        Arch(gate.Shop.Id).sprite = m_bakeryArch;
                    }

                    Tint(door, Color.white);
                    StartCoroutine(Fx.Bounce(door));
                }
            }
        }

        private SpriteRenderer Arch(string to)
        {
            return Art(to).Root.Find("Arch").GetComponent<SpriteRenderer>();
        }

        private static void Tint(Transform root, Color color)
        {
            // 첫 삽을 뜨기 전에 닫힌 문과 그 간판에도 잠금 색을 입힌다.
            foreach (SpriteRenderer renderer in root.GetComponentsInChildren<SpriteRenderer>(true))
            {
                renderer.color = color;
            }
        }

        // 장식을 Core 목록에 맞춘다: 없는 것은 만들고, 사라진 것은 지우고, 자리는 늘 다시 놓는다
        private void Build()
        {
            foreach (DecorationData decor in new List<DecorationData>(m_decor.Keys))
            {
                if (!m_plaza.Decor.Contains(decor))
                {
                    Destroy(m_decor[decor]);
                    m_decor.Remove(decor);
                }
            }

            foreach (DecorationData decor in m_plaza.Decor)
            {
                if (!m_decor.TryGetValue(decor, out GameObject go))
                {
                    go = CreateDecor(decor);
                    m_decor[decor] = go;
                }

                go.transform.localPosition = new Vector3(decor.Position.X, decor.Position.Y, 0f);
            }
        }

        private GameObject CreateDecor(DecorationData decor)
        {
            GameObject go = new GameObject(decor.Table.Id);
            go.transform.SetParent(transform, false);
            SpriteRenderer renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = m_frames.Get(decor.Table.Sprite)[0];
            // 월드 스프라이트는 밑변(피벗)으로 정렬(BakeryBaker.Renderer와 같은 규칙)
            renderer.spriteSortPoint = SpriteSortPoint.Pivot;

            if (decor.Table.Frames > 0)
            {
                Sprite[] loop = new Sprite[decor.Table.Frames];

                for (int i = 0; i < loop.Length; i++)
                {
                    loop[i] = m_frames.Get(decor.Table.Sprite + "_" + i)[0];
                }

                go.AddComponent<SpriteAnimator>().Play(renderer, loop, (float)decor.Table.FrameRate);
            }

            return go;
        }

        private void Bus_LayoutChanged(Events.LayoutChanged e)
        {
            if (e.Area == m_plaza)
            {
                Build();
                RefreshBanks();
                RefreshOutlines();
                m_dig.Refresh(m_editing);
            }
        }

        private void Bus_TargetChanged(Events.TargetChanged e)
        {
            if (e.Area == m_plaza && m_plaza.Target is PassageInteractable passage && passage.To != MillArea.k_Id)
            {
                StartCoroutine(Fx.Bounce(passage.To == VillageArea.k_Id ? m_stairs : Art(passage.To).Root));
            }

            if (e.Area == m_plaza && m_plaza.Target is ShopGateInteractable gate && m_gateTags.TryGetValue(gate, out MarkerView tag))
            {
                tag.Bounce();
            }

            if (e.Area == m_plaza && m_plaza.Target is ShoreInteractable shore)
            {
                Transform landmark = shore.IsHome ? m_homeDoor : m_jettySign;
                if (landmark != null)
                {
                    StartCoroutine(Fx.Bounce(landmark));
                }
            }

            if (e.Area == m_plaza && m_plaza.Target is StatueInteractable)
            {
                StartCoroutine(Fx.Bounce(m_statue));
            }

            if (e.Area == m_plaza && m_plaza.Target is PoopInteractable poop)
            {
                m_poopViews.Bounce(poop);
            }

            if (e.Area == m_plaza && m_plaza.Target is DigInteractable dig)
            {
                m_dig.Bounce(dig.Cell);
            }
        }

        private Vector3 StatueSparkPoint => SparkPoint(m_statue);

        // 그림 높이의 k_StatueSparkHeight 비율 자리(머리 위쪽)
        private static Vector3 SparkPoint(Transform thing)
        {
            Bounds body = thing.GetComponentInChildren<SpriteRenderer>().bounds;
            return new Vector3(thing.position.x, body.min.y + body.size.y * k_StatueSparkHeight, thing.position.z);
        }

        private void Update()
        {
            if (m_plaza == null)
            {
                return;
            }

            SyncGateTags();
            AnimateVillage();
            UpdateNeighborhood();

            if (m_waterFrames.Length > 0)
            {
                m_water.sprite = m_waterFrames[(int)(Time.time / k_WaterFrameSeconds) % m_waterFrames.Length];
            }

            m_rune.enabled = m_plaza.StatueOpen && m_plaza.Statue.Blessing.Active != null;
            if (!m_rune.enabled)
            {
                return;
            }

            float pulse = Mathf.Cos(m_glow * (2f * Mathf.PI / k_GlowSeconds));
            m_rune.color = new Color(1f, 1f, 1f, 0.76f + 0.24f * pulse);
            m_glow -= Time.deltaTime;

            if (m_glow > 0f)
            {
                return;
            }

            m_glow = k_GlowSeconds;
            Vector3 at = StatueSparkPoint;
            StartCoroutine(Fx.Burst(transform, m_square, at, k_GlowCount, k_GlowSpread, k_GlowLift, k_SparkGravity, k_SparkSeconds, k_SparkCells, k_SparkGold, k_SparkOrder));
        }

        // 설계 30: 빌면 석상이 톡 튀고 머리 위에서 반짝 알갱이가 튄다
        private void Bus_BlessingChanged(Events.BlessingChanged e)
        {
            if (!e.Prayed || !isActiveAndEnabled)
            {
                return;
            }

            Sparkle(m_statue);
        }

        private void Sparkle(Transform thing)
        {
            StartCoroutine(Fx.Bounce(thing));
            Vector3 at = SparkPoint(thing);
            StartCoroutine(Fx.Burst(transform, m_square, at, k_SparkCount, k_SparkSpread, k_SparkLift, k_SparkGravity, k_SparkSeconds, k_SparkCells, k_SparkLight, k_SparkOrder));
            StartCoroutine(Fx.Burst(transform, m_square, at, k_SparkCount, k_SparkSpread, k_SparkLift, k_SparkGravity, k_SparkSeconds, k_SparkCells, k_SparkGold, k_SparkOrder));
        }
    }
}
