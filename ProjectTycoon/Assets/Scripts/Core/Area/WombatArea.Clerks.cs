using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace ZooTycoon.Core
{
    // 설계 21 → 설계 38: 자리마다 점원 하나. 일할 수 있는 주민은 모든 곳이 공유한다.
    // 마을을 쓰지 않을 때만 곳마다 외부 후보를 뽑는다. 월급날은 Payroll(Mall)이, 점원 한 명의 할 일은 Clerk
    public abstract partial class WombatArea
    {
        private readonly List<Clerk> m_clerks = new List<Clerk>();
        // 그만두고 구멍으로 가는 중(자리는 이미 비었다)
        private readonly List<Clerk> m_leavingClerks = new List<Clerk>();
        private readonly List<Candidate> m_candidates = new List<Candidate>();
        private readonly List<VisitorTable> m_clerkLooks = new List<VisitorTable>();
        // 설계 22: 딴짓 중인 점원을 감싼 사물(웜뱃이 깨운다). 딴짓 시작·끝에 사물 목록을 다시 맞춘다
        private readonly Dictionary<Clerk, ClerkInteractable> m_clerkThings = new Dictionary<Clerk, ClerkInteractable>();
        // 설계 22: 지금 도는 대화들(깨우기 · 수다가 동시에 돈다). 새 대화는 같은 점원이 낀 앞 대화를 대신한다
        private readonly List<Dialogue> m_dialogues = new List<Dialogue>();
        private ClerkConfigTable m_clerkConfig;
        private int m_nextClerkId;

        public ClerkConfigTable ClerkConfig => m_clerkConfig;
        public IReadOnlyList<Clerk> Clerks => m_clerks;
        public Clerk ShiftLead { get; private set; }
        public double LeadWorkSeconds { get; private set; }
        public bool CanAssignLead => this is BakeryArea && m_clerks.Count(c => c.ResidentId != null) >= ClerkConfig.LeadMinResidents;
        private Village Village => Wombat.Worker.Wallet.Village;
        public bool HiresResidents => Village?.Enabled == true;

        // 놓지 않는 고정 점원 자리(농장 작업대 · 온천섬 물가). 저장은 자리 번호 대신 이것으로 되살린다
        internal virtual Interactable FixedClerkSlot => null;

        // 점원을 둘 수 있는 사물(점원 팝업의 자리 줄 순서). 점원이 없는 곳은 비었다
        public virtual IEnumerable<Interactable> ClerkSlots
        {
            get { yield break; }
        }

        // 점원이 드나드는 굴 구멍: 바닥은 입구, 안은 구멍 그림 속(빵집 · 농장 구멍은 같은 자리)
        internal Vector2 HoleFloor => Entrance;
        internal Vector2 HoleInside => new Vector2(Entrance.X, -(BurrowShape.k_EntranceFloorTop - 1) / BurrowShape.k_PixelsPerUnit);
        // 점원이 걷는 땅(웜뱃과 같다)
        internal BurrowNav ClerkNav => WombatNav;

        // 딴짓 중인 점원을 감싼 사물(곳의 사물 목록 맨 앞에 넣는다)
        protected IEnumerable<ClerkInteractable> ClerkThings => m_clerkThings.Values;

        public IReadOnlyList<Candidate> Candidates
        {
            get
            {
                if (HiresResidents)
                {
                    return Village.Residents.Where(CanHire).Select(AsCandidate).ToList();
                }

                FillCandidates();
                return m_candidates;
            }
        }

        private static bool CanHire(Resident resident)
        {
            return !resident.IsWorking && !resident.IsShopping;
        }

        private Candidate AsCandidate(Resident resident)
        {
            VisitorTable uniform = m_clerkLooks.FirstOrDefault(look => look.Area == LookArea);
            return new Candidate(resident.Name, resident.Skill, uniform ?? resident.Look, resident.Trait, resident.Id);
        }

        // 집 개선은 일할 때만 적용한다. 월급과 협상은 원래 일머리 기준이다.
        public int SkillFor(Candidate candidate)
        {
            return Clerk.SkillWithHouse(candidate.Skill, Village?.Find(candidate.ResidentId));
        }

        // 이 점원이 낀 대화. 없으면 null
        public Dialogue DialogueOf(Clerk clerk)
        {
            return m_dialogues.Find(d => d.Involves(clerk));
        }

        // 수다 상대: 나 말고 곳 안에 서 있는 가장 가까운 점원(일하는 중이어도 된다. 외출·퇴장·들어오는 중·이미 수다 중은 뺀다). 없으면 null
        internal Clerk ChatPartnerFor(Clerk me)
        {
            Clerk best = null;

            foreach (Clerk clerk in m_clerks)
            {
                if (clerk != me && clerk.CanChat && (best == null || Vector2.Distance(clerk.Position, me.Position) < Vector2.Distance(best.Position, me.Position)))
                {
                    best = clerk;
                }
            }

            return best;
        }

        public Dialogue StartDialogue(string dialogueId, Clerk clerk, Clerk partner = null)
        {
            StopDialogue(clerk);

            if (partner != null)
            {
                StopDialogue(partner);
            }

            Dialogue dialogue = new Dialogue(Tables.Get<DialogueTable>(dialogueId), Random, Bus, clerk, partner);
            m_dialogues.Add(dialogue);
            return dialogue;
        }

        internal void StopDialogue(Clerk clerk)
        {
            m_dialogues.RemoveAll(d => d.Involves(clerk));
        }

        // 이 사물에 붙은 점원. 없으면 null
        public Clerk ClerkOf(Interactable thing)
        {
            foreach (Clerk clerk in m_clerks)
            {
                if (clerk.Thing == thing)
                {
                    return clerk;
                }
            }

            return null;
        }

        // 점원 역할이 있는 사물인가(ClerkTable 행 = 사물 id)
        public bool CanStaff(Interactable thing)
        {
            foreach (ClerkTable role in Tables.GetAll<ClerkTable>())
            {
                if (role.Id == thing.Table.Id)
                {
                    return true;
                }
            }

            return false;
        }

        // 기본 월급 = 역할 baseWage × (1 + 일머리/100 × wagePerSkill), 정수
        public int WageFor(Candidate candidate, Interactable thing)
        {
            ClerkTable role = Tables.Get<ClerkTable>(thing.Table.Id);
            return Math.Max(1, (int)Math.Round(role.BaseWage * (1d + candidate.Skill / 100d * m_clerkConfig.WagePerSkill) * Trait.Boost(candidate.Trait, TraitTable.k_Wage)));
        }

        public Negotiation Negotiate(Candidate candidate, Interactable thing)
        {
            return new Negotiation(m_clerkConfig, Random, candidate.Skill, WageFor(candidate, thing));
        }

        // 고용: 첫 월급을 내고 구멍에서 나온다. 다음부터는 공통 월급날(Payroll). 자리가 찼거나 코인이 모자라면 실패
        public bool TryHire(Candidate candidate, Interactable thing, int wage)
        {
            if (wage <= 0 || !ClerkSlots.Contains(thing))
            {
                return false;
            }

            if (HiresResidents)
            {
                // 협상 중 다른 곳에 취직하거나 장을 보러 갔을 수 있다.
                Resident resident = Village.Find(candidate.ResidentId);

                if (resident == null || !CanHire(resident))
                {
                    return false;
                }

                candidate = AsCandidate(resident);
            }

            if (!CanStaff(thing) || ClerkOf(thing) != null || !Wombat.Worker.Wallet.TrySpendCoins(wage))
            {
                return false;
            }

            Clerk clerk = new Clerk(++m_nextClerkId, candidate, thing, wage, this);
            m_clerks.Add(clerk);

            if (!HiresResidents)
            {
                m_candidates.Remove(candidate);
                FillCandidates();
            }

            Bus.Publish(new Events.ClerkHired(clerk));
            Bus.Publish(new Events.CandidatesChanged(this));
            return true;
        }

        // 설계 69. 직책은 빵집에 하나. 교체할 때도 일자리와 월급은 그대로 둔다.
        public bool TrySetLead(Clerk clerk)
        {
            if (ShiftLead == clerk || (clerk != null && (clerk.ResidentId == null || !m_clerks.Contains(clerk) || !CanAssignLead)))
            {
                return false;
            }

            ShiftLead = clerk;
            LeadWorkSeconds = 0d;
            return true;
        }

        internal void RestoreLead(string residentId, double seconds)
        {
            if (string.IsNullOrEmpty(residentId))
            {
                return;
            }

            Clerk clerk = m_clerks.FirstOrDefault(c => c.ResidentId == residentId);
            if (clerk != null && TrySetLead(clerk) && seconds >= 0d)
            {
                LeadWorkSeconds = Math.Min(seconds, ClerkConfig.LeadSeconds);
            }
        }

        // 자리를 지킨 시간만 센다. 동료가 모두 일하고 있으면 부를 기회 하나를 남겨 둔다.
        private void TickLead(double dt)
        {
            if (ShiftLead == null || !ShiftLead.Working)
            {
                return;
            }

            LeadWorkSeconds = Math.Min(LeadWorkSeconds + dt, ClerkConfig.LeadSeconds);
            if (LeadWorkSeconds < ClerkConfig.LeadSeconds)
            {
                return;
            }

            foreach (Clerk other in m_clerks)
            {
                if (other != ShiftLead && other.Idling && !other.Away && other.Idle != IdleKind.Outing)
                {
                    LeadWorkSeconds = 0d;
                    ShiftLead.Bubble.Show(BubbleTable.k_LeadCall);
                    other.ResumeWork();
                    break;
                }
            }
        }

        // 설계 43: 저장할 대기 후보(아직 안 채웠으면 비었다)
        internal IReadOnlyList<Candidate> WaitingCandidates => m_candidates;

        // 저장한 점원을 값 없이 들인다(구멍에서 나와 자리로 간다. ClerkHired를 내지 않아 줌인 · 소리 · 이름 말하기가 없다)
        internal void RestoreClerk(Candidate candidate, Interactable thing, int wage, string product, double mood, BreadTable carriedBread, int carriedCount, double anglerProgress)
        {
            if (wage <= 0)
            {
                return;
            }

            if (candidate.ResidentId != null && Village?.Find(candidate.ResidentId) is Resident resident)
            {
                candidate = AsCandidate(resident);
            }

            Clerk clerk = new Clerk(++m_nextClerkId, candidate, thing, wage, this);
            clerk.Restore(mood, carriedBread, carriedCount);
            if (thing is AnglerInteractable && anglerProgress >= 0d && anglerProgress < 1d)
            {
                clerk.AnglerProgress = anglerProgress;
            }

            if (product != null)
            {
                clerk.TrySetProduct(product);
            }

            m_clerks.Add(clerk);
        }

        internal void RestoreCandidates(IEnumerable<Candidate> candidates)
        {
            m_candidates.Clear();
            m_candidates.AddRange(candidates);
        }

        // 주민은 바로 다시 고용할 수 있으므로 이전 그림도 즉시 지운다. 외부 점원만 구멍까지 걸어 나간다.
        public void Fire(Clerk clerk, FireReason reason)
        {
            if (!m_clerks.Remove(clerk))
            {
                return;
            }

            if (ShiftLead != null && (ShiftLead == clerk || !CanAssignLead))
            {
                TrySetLead(null);
            }

            clerk.Leave();
            if (clerk.ResidentId == null)
            {
                m_leavingClerks.Add(clerk);
            }
            else if (m_clerkThings.Remove(clerk))
            {
                OnClerkThingsChanged();
            }

            Bus.Publish(new Events.ClerkFired(clerk, reason));
            if (clerk.ResidentId != null)
            {
                Bus.Publish(new Events.ClerkLeft(clerk));
            }
        }

        public bool TryRefreshCandidates()
        {
            if (HiresResidents || !Wombat.Worker.Wallet.TrySpendCoins(m_clerkConfig.RefreshCost))
            {
                return false;
            }

            m_candidates.Clear();
            FillCandidates();
            Bus.Publish(new Events.CandidatesChanged(this));
            return true;
        }

        // 딴짓 점원 사물이 바뀌었다: 곳이 사물 목록을 다시 맞춘다
        protected virtual void OnClerkThingsChanged()
        {
        }

        private void InitClerks()
        {
            m_clerkConfig = Tables.Get<ClerkConfigTable>(ClerkConfigTable.k_Main);
            Bus.Subscribe<Events.ClerkCameBack>(e =>
            {
                if (e.Clerk.Home == this)
                {
                    e.Clerk.ArriveBack();
                }
            });

            // 곳마다 다른 점원(2026-10-06 사용자): 이 곳 종류 전용 외형(VisitorTable area)이 있으면 그 행들만, 없으면 area가 없는 기본 행
            List<VisitorTable> looks = Tables.GetAll<VisitorTable>().Where(look => look.Role == VisitorRole.Clerk).ToList();
            m_clerkLooks.AddRange(looks.Where(look => look.Area == LookArea));

            if (m_clerkLooks.Count == 0)
            {
                m_clerkLooks.AddRange(looks.Where(look => look.Area == null));
            }
        }

        // 점원 외형을 고르는 곳 종류 id(농장은 층이 여럿이어도 하나). 생성자에서 읽으니 하위 클래스의 필드에 기대지 않는다
        protected virtual string LookArea => Id;

        // 점원 틱 → 딴짓 사물 → 대화 → 나간 점원 정리
        private void TickClerks(double dt)
        {
            // 이동이나 딴짓이 끝난 틱 전체를 근무 시간으로 세지 않는다.
            bool wasWorking = ShiftLead?.Working == true;
            foreach (Clerk clerk in m_clerks)
            {
                clerk.OfflineWait = Math.Max(0d, clerk.OfflineWait - dt);
                clerk.Tick(dt);
            }

            if (wasWorking)
            {
                TickLead(dt);
            }

            SyncClerkThings();

            foreach (Dialogue dialogue in m_dialogues.ToArray())
            {
                dialogue.Tick(dt);
            }

            m_dialogues.RemoveAll(d => d.Done);

            for (int i = m_leavingClerks.Count - 1; i >= 0; i--)
            {
                Clerk clerk = m_leavingClerks[i];

                if (!clerk.Tick(dt))
                {
                    m_leavingClerks.RemoveAt(i);
                    Bus.Publish(new Events.ClerkLeft(clerk));
                }
            }
        }

        // 딴짓 중인 점원마다 사물 하나. 바뀌었을 때만 목록을 다시 맞춘다(대상은 다음 틱에 고른다)
        private void SyncClerkThings()
        {
            bool changed = false;

            foreach (Clerk clerk in new List<Clerk>(m_clerkThings.Keys))
            {
                if (!clerk.Idling || clerk.Away || !m_clerks.Contains(clerk))
                {
                    m_clerkThings.Remove(clerk);
                    changed = true;
                }
            }

            foreach (Clerk clerk in m_clerks)
            {
                if (clerk.Idling && !clerk.Away && !m_clerkThings.ContainsKey(clerk))
                {
                    m_clerkThings[clerk] = new ClerkInteractable(Tables.Get<InteractableTable>(ClerkInteractable.k_Id), clerk, this, () => clerk.Position);
                    changed = true;
                }
            }

            if (changed)
            {
                OnClerkThingsChanged();
            }
        }

        protected void RepathClerks()
        {
            foreach (Clerk clerk in m_clerks)
            {
                clerk.Repath();
            }

            foreach (Clerk clerk in m_leavingClerks)
            {
                clerk.Repath();
            }
        }

        private void FillCandidates()
        {
            while (m_candidates.Count < m_clerkConfig.CandidateCount)
            {
                m_candidates.Add(NewCandidate());
            }

            // 설계 59: 후보 중 하나는 꼭 특기가 있다
            IReadOnlyList<TraitTable> traits = Tables.GetAll<TraitTable>();

            if (traits.Count > 0 && m_clerkConfig.TraitChance > 0d && m_candidates.TrueForAll(c => c.Trait == null))
            {
                Candidate last = m_candidates[m_candidates.Count - 1];
                m_candidates[m_candidates.Count - 1] = new Candidate(last.Name, last.Skill, last.Look, Trait.Pick(traits, Random));
            }
        }

        // 이름은 대기 후보와 겹치지 않게, 일머리는 1 + ⌊99 × r^skew⌋, 외형은 clerk 행 중 균등
        private Candidate NewCandidate()
        {
            List<string> names = new List<string>();

            foreach (string name in m_clerkConfig.Names)
            {
                bool used = false;

                foreach (Candidate candidate in m_candidates)
                {
                    used |= candidate.Name == name;
                }

                if (!used)
                {
                    names.Add(name);
                }
            }

            string picked = names[Math.Min(names.Count - 1, (int)(Random.NextDouble() * names.Count))];
            int skill = 1 + (int)Math.Floor(99d * Math.Pow(Random.NextDouble(), m_clerkConfig.SkillSkew));
            VisitorTable look = m_clerkLooks[Math.Min(m_clerkLooks.Count - 1, (int)(Random.NextDouble() * m_clerkLooks.Count))];
            IReadOnlyList<TraitTable> traits = Tables.GetAll<TraitTable>();
            TraitTable trait = traits.Count > 0 && Random.NextDouble() < m_clerkConfig.TraitChance ? Trait.Pick(traits, Random) : null;
            return new Candidate(picked, skill, look, trait);
        }
    }
}
