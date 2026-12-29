using UnityEngine;

namespace HTY.Juice
{
    /// <summary>KTH_MyceliumShooter가 지금 조준하는 값.</summary>
    public class ShooterAim_HTY
    {
        readonly KTH_MyceliumShooter shooter = Object.FindFirstObjectByType<KTH_MyceliumShooter>();

        /// <summary>발사할 수 있을 만큼 당겨서 화살표가 보이는지.</summary>
        public bool HasArrow => shooter != null && shooter.isActiveAndEnabled && shooter.HasArrow;
        public Vector2 Origin => shooter.Origin;
        public Vector2 Direction => shooter.Direction;
        public float Length => shooter.Length;
    }
}
