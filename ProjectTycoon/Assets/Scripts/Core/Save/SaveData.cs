using System.Collections.Generic;

namespace ZooTycoon.Core
{
    // 설계 43: 저장 파일 한 장의 모양(GameKit SaveFile의 Data). 공개 필드만(Newtonsoft가 그대로 쓴다), id는 표 id, 좌표는 곳 좌표.
    // 저장하지 않는 것: 손님 · 줄 · 똥 · 웜뱃이 든 빵 · 진행 중인 평가 · 머물던 행상 · 점원의 딴짓
    public sealed class SaveData
    {
        public double Coins;
        public Dictionary<string, int> Items = new Dictionary<string, int>();
        // 걸린 축복 id(없으면 null) · 남은 초 · 쉬는 초
        public string Blessing;
        public double BlessingLeft;
        public double BlessingCooldown;
        // 유물 id → 별, 끼운 칸(빈 칸은 null), 주판 셈
        public Dictionary<string, int> Relics = new Dictionary<string, int>();
        public List<string> RelicSlots = new List<string>();
        public int RelicSales;
        // 가게 id → 별
        public Dictionary<string, int> Stars = new Dictionary<string, int>();
        public double UntilPayday;
        public double OfflineOrderProgress;
        public double OfflineDishProgress;
        public double OfflineElapsed;
        public double OfflineFirstPayday;
        public double OfflineUnpaid;
        public string HeldBread;
        public int HeldCount;
        // 빵집 · 광장 · 농장 층마다 하나(곳 id)
        public List<AreaSave> Areas = new List<AreaSave>();
        // 설계 54: 퀘스트 걸음(id, 사슬이 끝났으면 null · 행 번호) · 사건 종류 진행, 오늘의 일. 없으면(옛 저장) 사슬 처음부터 · 다음 틱에 새로 뽑는다
        public string QuestId;
        public int QuestIndex;
        public int QuestProgress;
        // 설계 59: 숨는 걸음의 조건이 됐나
        public bool QuestRevealed;
        public MissionsSave Missions;
        // 설계 59: 웜뱃이 있던 곳(없으면 빵집) · 우편함(없으면 옛 저장: 빵집 문 열림 · 편지 없음)
        public string Area;
        public MailSave Mail;
        public List<RequestSave> Requests;
        public VillageSave Village;
    }

    public sealed class ClosingGuestSave
    {
        public string Look;
        public string Resident;
        public string Dish;
        public int Tank;
        public int Table;
        public int Seat;
        public bool Taken;
        public bool Cut;
        public bool Served;
        public double Remaining;
        public double Patience;
        public double Tip;
    }

    public sealed class VillageSave
    {
        public bool Enabled;
        public string Visiting;
        public List<HomeSave> Homes = new List<HomeSave>();
        public bool Connected;
        public bool? StoriesOpen;
        public StoryStage GuestCloudStory;
        public bool? DewInvited;
        public CheckoutLesson ReadLesson;
        public MealMemory DewMeal;
        public OrchardStage? Orchard;
        public BranchState BrookBranch;
        public BranchState PineBranch;
        public FruitOrder BrookOrder;
        public FruitOrder PineOrder;
        public CafeStage Cafe;
        public BakeryChapterSave BakeryChapter;
        public List<ClosingGuestSave> ClosingGuests;
        public string TrackedStory;
        public string SupperBread;
        public bool SupperSeen;
        public double DeliveryElapsed;
        public int Shipped;
        public double Revenue;
    }

    public sealed class HomeSave
    {
        public string ResidentId;
        public int Skill;
        public int Level;
        public bool WishGranted;
        public bool HasSapling;
        public StoryStage Story;
        public Dictionary<string, int> Furniture;
    }

    // 설계 59 ⓒ: 점원의 부탁(곳 id · 점원 차례 · 종류 · 남은 초 · 부탁 때 단계)
    public sealed class RequestSave
    {
        public string Area;
        public int Clerk;
        public string Kind;
        public double Left;
        public int LevelAt;
    }

    public sealed class MailSave
    {
        public List<string> Arrived = new List<string>();
        public List<string> Read = new List<string>();
    }

    // 설계 54: 오늘의 일 — 하루(yyyy-MM-dd) · 미션(표 id · 진행 · 받음) · 하루 점수 · 연 상자
    public sealed class MissionsSave
    {
        public string Day;
        public List<MissionSave> List = new List<MissionSave>();
        public int Points;
        public List<int> Opened = new List<int>();
    }

    public sealed class MissionSave
    {
        public string Id;
        public int Progress;
        public bool Claimed;
    }

    // 곳 하나. 곳마다 쓰는 칸만 채운다(빵집: 칸 · 사물 · 빵 · 평가, 농장: 열림 · 칸 · 밭 · 작물, 광장: 사물 · 행상, 낚시터: Fishing, 횟집: 열림 · 칸 · 사물)
    public sealed class AreaSave
    {
        public string Id;
        // 판 칸 [열, 줄]
        public List<int[]> Cells = new List<int[]>();
        public List<ThingSave> Things = new List<ThingSave>();
        public Dictionary<string, int> Stored = new Dictionary<string, int>();
        public Dictionary<string, int> Upgrades = new Dictionary<string, int>();
        public List<ClerkSave> Clerks = new List<ClerkSave>();
        public string LeadResidentId;
        public double LeadWorkSeconds;
        public List<CandidateSave> Candidates = new List<CandidateSave>();
        // 연 빵(빵집) · 연 작물(농장 1층, 층 공용)
        public List<string> Unlocked = new List<string>();
        public double EvaluationCooldown;
        public bool Open;
        public bool? Restored;
        public List<PlotSave> Plots = new List<PlotSave>();
        public double MerchantUntil;
        // 설계 65: 광장 둑을 친 횟수(첫 타에 값을 냈으니 남긴다)
        public int DamHits;
        // 호숫가 나루로 낚시터에 들어왔다면 복귀할 때만 사용한다. 옛 저장은 기존 문으로.
        public bool FromJetty;
        public FishingSave Fishing;
    }


    // 설계 52 우물 낚시: 낚시터는 어종 기록(걸린 물고기 · 던진 줄 · 좌대 손님은 저장하지 않는다). 옛 저장의 단계 · 말뚝 · 업그레이드 칸은 읽지 않는다.
    // 설계 61: 닿은 섬(index), 놓은 좌대 [섬, 번호]. 설계 53의 Opened · Flooded · Pulled는 읽지 않는다
    public sealed class FishingSave
    {
        public Dictionary<string, FishRecord> Log = new Dictionary<string, FishRecord>();
        public List<int> Reached = new List<int>();
        public List<int[]> Seats = new List<int[]>();
    }

    // 놓인 사물 하나(놓인 순서). 진열대는 빵 · 재고, 오븐은 빵 · 남은 초 · 다 구운 수 · 마지막 빵, 설계 47 수조는 회 id → 마리 수(없으면 null)
    public sealed class ThingSave
    {
        public string Kind;
        public float X;
        public float Y;
        public string Bread;
        public int Stock;
        public string LastBread;
        public double Remaining;
        public int Ready;
        public Dictionary<string, int> Fish;
    }

    // 점원 하나. Thing = 그 곳 놓인 사물 순서 번호(농장 작업대와 낚시터 고정 자리는 −1)
    public sealed class ClerkSave
    {
        public int Thing;
        public string ResidentId;
        public string Name;
        public int Skill;
        public int Wage;
        public string Look;
        public string Product;
        // 손에 든 빵은 다음에 구울 빵(Product)과 다를 수 있다.
        public string CarriedBread;
        public int CarriedCount;
        public double AnglerProgress;
        public double OfflineWait;
        // 설계 59: 특기(TraitTable id, 없으면 null)
        public string Trait;
        // 설계 59 ⓒ: 기분(옛 저장은 1)
        public double Mood = 1d;
    }

    public sealed class CandidateSave
    {
        public string Name;
        public int Skill;
        public string Look;
        public string Trait;
    }

    public sealed class PlotSave
    {
        public int Col;
        public int Row;
        public bool Tilled;
        public string Crop;
        public double Remaining;
        public bool Fertilized;
    }
}
