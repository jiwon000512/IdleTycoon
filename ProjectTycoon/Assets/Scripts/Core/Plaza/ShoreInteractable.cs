using System.Numerics;

namespace ZooTycoon.Core
{
    // 호숫가는 걸어서 건넌다. 집과 나루는 바로 옆을 지나갈 수 있게 직접 누를 때만 연다.
    public sealed class ShoreInteractable : Interactable
    {
        public const string k_Home = "home";
        public const string k_Jetty = "jetty";

        private readonly PlazaArea m_plaza;

        public bool IsHome => Table.Id == k_Home;
        public Vector2 Position => IsHome ? m_plaza.Layout.Home : m_plaza.Layout.Jetty;
        public bool Available => IsHome ? m_plaza.Layout.LakeOpen : m_plaza.JettyOpen;

        internal ShoreInteractable(InteractableTable table, PlazaArea plaza) : base(table, plaza)
        {
            m_plaza = plaza;
        }

        public override float DistanceTo(Vector2 p)
        {
            return Available ? Vector2.Distance(p, Position) : float.MaxValue;
        }

        public override Vector2? GuidePoint(Vector2 from)
        {
            return Position;
        }

        internal void Visit()
        {
            if (!Available)
            {
                return;
            }

            if (IsHome)
            {
                Area.Bus.Publish(new Events.HomeOpened());
            }
            else
            {
                m_plaza.SailToFishing();
            }
        }
    }
}
