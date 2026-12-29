using System.Reflection;
using UnityEngine;

namespace HTY.Juice
{
    /// <summary>
    /// KTH_MyceliumShooter가 지금 조준하는 값. KTH가 공개하지 않아 이름으로 찾아 읽는다.
    /// 수분 소모량도 실제로 차감되는 값을 그대로 읽으므로 KTH_ShooterSettings와 증강이 모두 반영된다.
    /// </summary>
    public class ShooterAim_HTY
    {
        const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

        readonly KTH_MyceliumShooter shooter;
        readonly FieldInfo active = Field("aiming"), origin = Field("origin"), direction = Field("direction"), length = Field("length"), settings = Field("settings");
        readonly PropertyInfo cost = Property("MoistureCost"), canPay = Property("CanPay");

        public ShooterAim_HTY()
        {
            shooter = Object.FindFirstObjectByType<KTH_MyceliumShooter>();
            if (active != null && origin != null && direction != null && length != null && settings != null && cost != null && canPay != null) return;
            shooter = null;
            Debug.LogWarning("KTH_MyceliumShooter에서 조준 값을 찾지 못해 당기는 이펙트와 수분 소모량이 나오지 않습니다.");
        }

        public bool IsActive => shooter != null && shooter.isActiveAndEnabled && (bool)active.GetValue(shooter);
        public Vector2 Origin => (Vector2)origin.GetValue(shooter);
        public Vector2 Direction => (Vector2)direction.GetValue(shooter);
        public float Length => (float)length.GetValue(shooter);

        /// <summary>발사할 수 있을 만큼 당겨서 화살표가 보이는지.</summary>
        public bool HasArrow => IsActive && Length >= Settings.MinLength;
        public KTH_ShooterSettings Settings => (KTH_ShooterSettings)settings.GetValue(shooter);

        /// <summary>지금 놓으면 쓰는 수분.</summary>
        public int MoistureCost => (int)cost.GetValue(shooter);
        public bool CanPay => (bool)canPay.GetValue(shooter);

        static FieldInfo Field(string name) => typeof(KTH_MyceliumShooter).GetField(name, Private);
        static PropertyInfo Property(string name) => typeof(KTH_MyceliumShooter).GetProperty(name, Private);
    }
}
