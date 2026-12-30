using UnityEngine;
using ZooTycoon.Core;

namespace ZooTycoon.World
{
    public sealed partial class PlazaView
    {
        public IAreaView CreateMill(MillArea area, PlazaView prefab, Vector3 origin) =>
            new MillView(this, area, prefab, origin);

        private sealed class MillView : IAreaView
        {
            public Transform Wombat { get; }
            public Vector3 Origin { get; }
            public Rect Bounds { get; }

            public MillView(PlazaView art, MillArea area, PlazaView prefab, Vector3 origin)
            {
                Origin = origin;
                Transform root = new GameObject(area.Id).transform;
                root.SetParent(art.transform.parent, false);
                root.position = origin;
                Instantiate(prefab.transform.Find("Backdrop"), root, false);
                BurrowShape.Result ground = area.Ground;
                const float unit = BurrowShape.k_PixelsPerUnit;
                float x = ground.OriginX / unit;
                float y = -ground.OriginY / unit;
                Bounds = new Rect(origin.x + x, origin.y + y - ground.Height / unit,
                    ground.Width / unit, ground.Height / unit - 1.08f);
                Sprite floor = BurrowPainter.Paint(ground, art.m_floorTile, art.m_wallTile, art.m_wallFace);
                art.Place(root, floor, x, y, -2000);
                art.destroyCancellationToken.Register(() =>
                {
                    Destroy(floor.texture);
                    Destroy(floor);
                });
                WombatView player = Instantiate(prefab.m_wombat, root);
                Wombat = player.transform;
                player.Bind(area, root, art.m_frames);
            }

            public void SetEditing(bool editing) { }
            public void SetHeld(IPlaced held) { }
            public void ShowGhost(IPlacedKind kind, System.Numerics.Vector2 at, bool ok) { }
            public void HideGhost() { }
        }
    }
}
