using DG.Tweening;
using UnityEngine;

namespace JCY
{
    /// <summary>
    /// 포자와 음식이 터질 때의 먼지 가루와 퍼지는 고리. 포자 그림도 여기서 만든다.
    /// 필요한 능력이 자동으로 붙여 주므로 씬에 없어도 된다.
    /// </summary>
    public class BurstEffect_JCY : MonoBehaviour
    {
        private const float PixelsPerUnit = 32f; // 균사 캔버스의 도트 크기와 맞춘다.
        private const int SortingOrder = 16;     // 균사(10)보다 위.

        private ParticleSystem particles;
        private Material particleMaterial;
        private Sprite ringSprite;

        /// <summary>잔털이 난 둥근 포자.</summary>
        public Sprite SporeSprite { get; private set; }

        /// <summary>포자를 감싸는 은은한 빛.</summary>
        public Sprite GlowSprite { get; private set; }

        /// <summary>가루를 사방으로 터뜨린다. 빠르게 튀어나와 곧 느려지고, 천천히 떠다니다 사라진다.</summary>
        public void Puff(Vector2 center, int count, float speed, float radius, Color color)
        {
            for (int i = 0; i < count; i++)
            {
                float angle = Random.Range(0f, Mathf.PI * 2f);
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Emit(center + direction * (radius * Random.value), direction * (speed * Random.Range(0.25f, 1f)),
                    Random.Range(0.04f, 0.11f), Random.Range(0.5f, 1.3f), color);
            }
        }

        /// <summary>가루를 direction 쪽으로 부채꼴로 뿜는다. spread는 한쪽으로 벌어지는 각도이다.</summary>
        public void Spray(Vector2 origin, Vector2 direction, float spread, int count, float speed, Color color)
        {
            for (int i = 0; i < count; i++)
            {
                Vector2 heading = Quaternion.Euler(0f, 0f, Random.Range(-spread, spread)) * direction;
                Emit(origin, heading * (speed * Random.Range(0.25f, 1f)), Random.Range(0.04f, 0.1f), Random.Range(0.35f, 0.9f), color);
            }
        }

        /// <summary>떠다니는 포자에서 가루 한 톨이 흩날린다.</summary>
        public void Shed(Vector2 position, Color color)
        {
            Vector2 drift = Random.insideUnitCircle * 0.25f + Vector2.down * 0.1f;
            Emit(position + Random.insideUnitCircle * 0.14f, drift, Random.Range(0.03f, 0.06f), Random.Range(0.8f, 1.6f), color);
        }

        /// <summary>충격파 고리가 radius까지 퍼지며 사라진다.</summary>
        public void Ring(Vector2 center, float radius, float duration, Color color)
        {
            SpriteRenderer ring = CreateSprite("BurstRing_JCY", ringSprite, SortingOrder - 1);
            ring.transform.position = ToWorld(center);
            ring.color = color;

            float fullScale = radius / ringSprite.bounds.extents.x;
            ring.transform.localScale = Vector3.one * (fullScale * 0.15f);
            ring.transform.DOScale(fullScale, duration).SetEase(Ease.OutCubic).SetLink(ring.gameObject);
            DOVirtual.Float(color.a, 0f, duration, alpha =>
                {
                    color.a = alpha;
                    ring.color = color;
                })
                .SetEase(Ease.InQuad)
                .SetLink(ring.gameObject)
                .OnComplete(() => Destroy(ring.gameObject));
        }

        public SpriteRenderer CreateSprite(string objectName, Sprite sprite, int order)
        {
            var spriteObject = new GameObject(objectName) { layer = gameObject.layer };
            var spriteRenderer = spriteObject.AddComponent<SpriteRenderer>();
            spriteRenderer.sprite = sprite;
            spriteRenderer.sortingOrder = order;
            return spriteRenderer;
        }

        public Vector3 ToWorld(Vector2 position) => new Vector3(position.x, position.y, transform.position.z);

        private void Awake()
        {
            SporeSprite = CreateSporeSprite();
            GlowSprite = CreateSprite(25, distance => distance < 5f ? 0.3f : distance < 8.5f ? 0.15f : distance < 12f ? 0.06f : 0f);
            ringSprite = CreateSprite(65, distance => distance > 29f && distance < 32f ? 1f : 0f);
            CreateParticles();
        }

        private void OnDestroy()
        {
            foreach (Sprite sprite in new[] { SporeSprite, GlowSprite, ringSprite })
            {
                if (sprite == null) continue;
                Destroy(sprite.texture);
                Destroy(sprite);
            }
            if (particles != null) Destroy(particles.gameObject);
            Destroy(particleMaterial);
        }

        private void Emit(Vector2 position, Vector2 velocity, float size, float lifetime, Color color)
        {
            particles.Emit(new ParticleSystem.EmitParams
            {
                position = ToWorld(position),
                velocity = velocity,
                startSize = size,
                startLifetime = lifetime,
                startColor = Color.Lerp(color, Color.white, Random.value * 0.4f)
            }, 1);
        }

        private void CreateParticles()
        {
            var particleObject = new GameObject("BurstDust_JCY") { layer = gameObject.layer };
            particles = particleObject.AddComponent<ParticleSystem>();
            particles.Stop();

            ParticleSystem.MainModule main = particles.main;
            main.loop = false;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 1500;
            ParticleSystem.EmissionModule emission = particles.emission;
            emission.enabled = false; // 필요할 때 Emit으로만 내보낸다.
            ParticleSystem.ShapeModule shape = particles.shape;
            shape.enabled = false;

            // 공기 저항으로 금방 느려진 뒤 하늘하늘 흔들린다.
            ParticleSystem.LimitVelocityOverLifetimeModule limit = particles.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.limit = 0.15f;
            limit.dampen = 0.12f;
            ParticleSystem.NoiseModule noise = particles.noise;
            noise.enabled = true;
            noise.strength = 0.15f;
            noise.frequency = 0.8f;

            ParticleSystem.ColorOverLifetimeModule fade = particles.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;

            particleMaterial = RoundParticle_JCY.CreateMaterial();
            var particleRenderer = particleObject.GetComponent<ParticleSystemRenderer>();
            particleRenderer.sharedMaterial = particleMaterial;
            particleRenderer.sortingOrder = SortingOrder;
        }

        // 가운데에서의 거리로 투명도를 정하는 흰 그림. 색은 SpriteRenderer가 입힌다.
        private static Sprite CreateSprite(int size, System.Func<float, float> alphaAt)
        {
            var pixels = new Color32[size * size];
            float center = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float distance = Mathf.Sqrt((x - center) * (x - center) + (y - center) * (y - center));
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alphaAt(distance));
                }
            }
            return CreateSprite(size, pixels);
        }

        private static Sprite CreateSporeSprite()
        {
            // . 비움  o 테두리  b 몸통  l 밝은 곳  w 반짝임  h 잔털
            string[] rows =
            {
                "......h......",
                "..h...h...h..",
                "...h.ooo.h...",
                "....obbbo....",
                "...obllbbo...",
                "..oblwlbbbo..",
                "hhobllbbbbohh",
                "..obbbbbbdo..",
                "...obbbbdo...",
                "....obddo....",
                "...h.ooo.h...",
                "..h...h...h..",
                "......h......"
            };
            int size = rows.Length;
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++) pixels[(size - 1 - y) * size + x] = GetSporeColor(rows[y][x]);
            }
            return CreateSprite(size, pixels);
        }

        private static Color32 GetSporeColor(char symbol)
        {
            switch (symbol)
            {
                case 'o': return new Color32(0x8a, 0x6a, 0x2c, 0xff);
                case 'd': return new Color32(0xc7, 0x9a, 0x45, 0xff);
                case 'b': return new Color32(0xe3, 0xbd, 0x69, 0xff);
                case 'l': return new Color32(0xf6, 0xe0, 0xa0, 0xff);
                case 'w': return new Color32(0xff, 0xfa, 0xe6, 0xff);
                case 'h': return new Color32(0xf0, 0xd5, 0x8a, 0x99);
                default: return new Color32(0, 0, 0, 0);
            }
        }

        private static Sprite CreateSprite(int size, Color32[] pixels)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            texture.SetPixels32(pixels);
            texture.Apply(false);
            return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), PixelsPerUnit, 0, SpriteMeshType.FullRect);
        }
    }
}
