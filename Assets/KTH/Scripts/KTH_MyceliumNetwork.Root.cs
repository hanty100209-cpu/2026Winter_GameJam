using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

/// <summary>
/// 뿌리. 평소 줄기가 마우스 쪽으로 빽빽하게 몰려 자라며, 꺾이지 않고 벽과 껍질을 파고든다.
/// 누르고 있는 동안만 자라고, 떼면 그 자리에서 멈춘다. 수분은 JunDay가 더 말린다.
/// </summary>
public partial class KTH_MyceliumNetwork
{
    private class Strand : Tip
    {
        public Vector2 start;
        public float lane;  // 다발의 가운데에서 옆으로 벗어난 자리
        public float life;  // 벽을 파다가 지칠 때까지 남은 시간
        public bool isDead;
        // 막고 있는 것. 셋 중 하나만 쓴다
        public JunShelf shelf;
        public int tile;    // 선반에서 파고 있는 칸
        public KTH_Food shell;
        public bool isSolid;
        public Vector2 pressPoint, pressDirection;
        public float deep, sunk; // 뚫어야 하는 깊이와 지금까지 박힌 깊이

        public bool IsPressing => shelf != null || shell != null || isSolid;
    }

    private class Root
    {
        public Vector2 from, aim;
        public float angle, time, wait, bite;
        public readonly List<Strand> strands = new List<Strand>();
        public readonly List<Vector2> trail = new List<Vector2>(); // 마디를 남긴 자리
    }

    /// <summary>뿌리 가닥 끝의 모습. 불꽃을 그릴 때 쓴다.</summary>
    public struct RootTip
    {
        public Vector2 position, direction;
        public bool isPressing; // 벽이나 껍질을 파고 있는지
    }

    private const float MaxWallDepth = 1.6f;
    private const float RootTurnStart = 0.4f; // 마우스가 이보다 가까우면 방향을 바꾸지 않는다
    private const int RootSpotAttempts = 14;

    private readonly Dictionary<Object, List<Strand>> pressing = new Dictionary<Object, List<Strand>>();
    private readonly List<Strand> inFood = new List<Strand>();
    private Root root;

    private static JunBalance.RootRules Rules => JunBalance.Current.root;

    public bool HasRoot => Stats.Has(KTH_MyceliumStat.RootOn);
    public bool IsRooting => root != null;
    /// <summary>지금 뿌리를 누르고 있은 시간 (초).</summary>
    public float RootTime => root != null ? root.time : 0f;

    /// <summary>뿌리를 뻗기 시작했을 때 (시작한 위치, 방향).</summary>
    public event System.Action<Vector2, Vector2> RootStarted;

    /// <summary>지금 자라는 뿌리 가닥의 끝을 found에 담는다.</summary>
    public void GetRootTips(List<RootTip> found)
    {
        found.Clear();
        if (root == null) return;
        foreach (Strand strand in root.strands)
            found.Add(new RootTip { position = strand.position, direction = strand.IsPressing ? strand.pressDirection : ToDirection(strand.heading), isPressing = strand.IsPressing });
    }

    /// <summary>origin에서 aim 쪽으로 뿌리를 뻗기 시작한다.</summary>
    public void StartRoot(Vector2 origin, Vector2 aim)
    {
        if (!HasRoot) return;
        EndRoot();
        Vector2 toAim = aim - origin;
        root = new Root
        {
            from = origin,
            aim = aim,
            angle = toAim.magnitude < 0.3f ? -Mathf.PI * 0.5f : Mathf.Atan2(toAim.y, toAim.x)
        };
        root.trail.Add(origin);
        RootStarted?.Invoke(origin, ToDirection(root.angle));
        if (Stats.Has(KTH_MyceliumStat.RootBlast)) Spores.Blast(origin, Rules.blastRadius, Rules.blastThreads);
    }

    public void AimRoot(Vector2 aim)
    {
        if (root != null) root.aim = aim;
    }

    /// <summary>손을 뗐을 때. 가닥이 닿은 곳에 이어 쏠 수 있는 마디가 남는다.</summary>
    public void EndRoot()
    {
        if (root == null) return;
        foreach (Strand strand in root.strands) LeaveNode(strand);
        root = null;
        tips.RemoveAll(tip => tip.isRootTwig);
    }

    private void CancelRoot() => root = null;

    private void GrowRoot(float deltaTime)
    {
        if (root == null) return;
        root.time += deltaTime;
        Vector2 toAim = root.aim - root.from;
        if (toAim.magnitude > RootTurnStart)
            root.angle = Mathf.MoveTowardsAngle(root.angle * Mathf.Rad2Deg, Mathf.Atan2(toAim.y, toAim.x) * Mathf.Rad2Deg, Rules.turn * Mathf.Rad2Deg * deltaTime) * Mathf.Deg2Rad;

        int most = Mathf.Max(1, Stats.GetInt(KTH_MyceliumStat.RootCount, Rules.count));
        root.wait -= deltaTime;
        if (root.strands.Count < most && root.wait <= 0f)
        {
            root.wait = Rules.every * Random.Range(0.7f, 1.3f) * Rules.count / most;
            root.strands.Add(CreateStrand(most));
        }

        float range = Stats.Get(KTH_MyceliumStat.RootRange, Rules.range);
        float pace = Rules.speed * range / Rules.range * Mathf.Min(1f, 0.3f + root.time / Rules.ease * 0.7f) * deltaTime;
        foreach (Strand strand in root.strands)
        {
            if (strand.IsPressing)
            {
                if (IsHolding(strand))
                {
                    Sink(strand, deltaTime);
                    continue;
                }
                // 막고 있던 것이 사라지면 다시 나아간다.
                strand.shelf = null;
                strand.shell = null;
                strand.food = FindFoodAt(strand.position);
            }
            strand.budget += pace * strand.speedScale * (strand.food != null && !strand.food.IsFullyInfected ? Rules.inFood : 1f);
            while (strand.budget > 0f && !strand.IsPressing && !strand.isDead) StepStrand(strand, range);
        }
        foreach (Strand strand in root.strands)
        {
            if (strand.isDead) LeaveNode(strand);
        }
        root.strands.RemoveAll(strand => strand.isDead);

        foreach (Strand strand in root.strands) Spores.TouchByRoot(strand.position, Rules.reach);
        Bite(deltaTime, most);
    }

    /// <summary>둘레에 이미 자란 균사 가운데 한 곳에서 새 가닥을 낸다.</summary>
    private Strand CreateStrand(int most)
    {
        Vector2 spot = root.from;
        IndexSegments();
        for (int i = 0; i < RootSpotAttempts; i++)
        {
            var near = root.from + new Vector2(Random.Range(-Rules.gather, Rules.gather), Random.Range(-Rules.gather, Rules.gather));
            if (!segmentCells.TryGetValue(ToCell(near), out List<int> cell) || cell.Count == 0) continue;
            Vector2 point = segments[cell[Random.Range(0, cell.Count)]].to;
            if (Vector2.Distance(point, root.from) >= Rules.gather || IsBlocked(root.from, point, out _)) continue;
            spot = point;
            break;
        }
        KTH_Food food = FindFoodAt(spot);
        return new Strand
        {
            position = spot,
            start = spot,
            heading = root.angle + Random.Range(-0.9f, 0.9f),
            lane = Random.Range(-1f, 1f) * Rules.lane * Mathf.Min(2.2f, Mathf.Sqrt((float)most / Rules.count)),
            remaining = Stats.Get(KTH_MyceliumStat.RootRange, Rules.range) * Random.Range(0.55f, 1f),
            speedScale = Random.Range(0.75f, 1.25f),
            life = Random.Range(1.2f, 2.6f),
            isRootTwig = true,
            food = food,
            lastFood = food
        };
    }

    /// <summary>평소 줄기와 같은 걸음. 다른 점은 다발의 가운데 선으로 모여들고, 막히면 꺾이지 않고 파고드는 것이다.</summary>
    private void StepStrand(Strand strand, float range)
    {
        float length = Mathf.Min(Random.Range(Mold.step.x, Mold.step.y), Mathf.Max(0.02f, strand.remaining));
        Vector2 forward = ToDirection(root.angle);
        Vector2 offset = strand.position - root.from;
        float along = Vector2.Dot(offset, forward);
        float side = offset.y * forward.x - offset.x * forward.y;

        float wanted = root.angle + Mathf.Clamp((strand.lane - side) * 1.3f, -1f, 1f);
        strand.heading = Mathf.MoveTowardsAngle(strand.heading * Mathf.Rad2Deg, wanted * Mathf.Rad2Deg, Rules.bend * length * Mathf.Rad2Deg) * Mathf.Deg2Rad;
        strand.drift = strand.drift * 0.75f + Random.Range(-Mold.wobble, Mold.wobble);
        Vector2 direction = ToDirection(strand.heading + strand.drift);
        strand.budget -= length;
        if (TryPress(strand, direction, length)) return;

        Vector2 next = strand.position + direction * length;
        TouchFoods(strand, direction, length);
        Spores.TouchMushrooms(next);
        AddSegment(strand.position, next, 0);
        strand.position = next;
        strand.remaining -= length;
        if (strand.remaining <= 0.02f || along > range)
        {
            strand.isDead = true;
            return;
        }
        TryBranch(strand);
    }

    /// <summary>앞이 벽이나 단단한 껍질이면 부딪힌 방향 그대로 파고들기 시작한다.</summary>
    private bool TryPress(Strand strand, Vector2 direction, float length)
    {
        if (FindWall(strand.position, direction, length, out _, out _, out RaycastHit2D contact))
        {
            if (contact) contact.collider.TryGetComponent(out strand.shelf);
            if (strand.shelf != null) strand.tile = strand.shelf.TileAt(contact.point + direction * 0.1f);
            strand.isSolid = strand.shelf == null;
            strand.deep = strand.isSolid ? 0f : MeasureDepth(strand.position, direction);
        }
        else
        {
            KTH_Food food = FindFoodAt(strand.position + direction * length);
            if (food == null || food.Shell <= 0f) return false;
            strand.shell = food;
            strand.deep = food.Radius;
        }
        strand.pressPoint = strand.position;
        strand.pressDirection = direction;
        strand.sunk = 0f;
        return true;
    }

    private float MeasureDepth(Vector2 from, Vector2 direction)
    {
        float depth = 0.15f;
        while (depth < MaxWallDepth && Physics2D.OverlapPoint(from + direction * (depth + 0.1f), settings.WallLayers)) depth += 0.05f;
        return depth;
    }

    private static bool IsHolding(Strand strand) =>
        strand.isSolid || (strand.shelf != null ? strand.shelf.IsSolid(strand.tile) : strand.shell.Shell > 0f);

    /// <summary>깎인 깊이만큼 곧게 박혀 들어간다. 지치면 멎고 뒤에서 새 가닥이 온다.</summary>
    private void Sink(Strand strand, float deltaTime)
    {
        strand.life -= deltaTime;
        if (strand.life <= 0f)
        {
            strand.isDead = true;
            return;
        }
        float goal = strand.deep * GetWorn(strand) * 0.92f;
        float step = Mathf.Min(goal - strand.sunk, Rules.speed * 1.5f * deltaTime);
        if (step < 0.02f) return;
        strand.sunk += step;
        float sway = Mathf.Sin(strand.sunk * 14f + strand.lane * 9f) * 0.035f;
        Vector2 next = strand.pressPoint + strand.pressDirection * strand.sunk + Vector2.Perpendicular(strand.pressDirection) * sway;
        DrawSegment(strand.position, next, 0); // 벽 속에서는 이어 쏠 수 없으므로 그리기만 한다
        strand.position = next;
    }

    private static float GetWorn(Strand strand) => strand.shelf != null ? strand.shelf.GetWorn(strand.tile) : strand.shell != null ? strand.shell.ShellWorn : 0f;

    /// <summary>같은 곳을 미는 가닥이 많을수록 세게 판다. 음식 속에 있는 가닥은 음식을 파먹는다.</summary>
    private void Bite(float deltaTime, int most)
    {
        root.bite += deltaTime;
        if (root.bite < Rules.bite) return;
        float time = root.bite;
        root.bite = 0f;

        foreach (List<Strand> group in pressing.Values) group.Clear();
        inFood.Clear();
        foreach (Strand strand in root.strands)
        {
            Object target = strand.shelf != null ? strand.shelf : strand.shell;
            if (target != null)
            {
                if (!pressing.TryGetValue(target, out List<Strand> group)) pressing.Add(target, group = new List<Strand>());
                group.Add(strand);
            }
            else if (!strand.isSolid && strand.food != null && !strand.food.IsFullyInfected && strand.food.Shell <= 0f) inFood.Add(strand);
        }

        float power = Stats.Get(KTH_MyceliumStat.RootPower, Rules.dig) * time * (1f + Rules.surge * (most - Rules.count));
        foreach (List<Strand> group in pressing.Values)
        {
            if (group.Count > 0) Bore(group, power * group.Count);
        }
        for (int i = 0; i < inFood.Count; i += 5) // 가닥이 많으면 음식도 여러 군데를 판다
        {
            Strand strand = inFood[Random.Range(0, inFood.Count)];
            InfectFood(strand.food, strand.position);
            strand.food.Pierce(Rules.rot);
        }
    }

    /// <summary>처음엔 꾸준히 깎다가, 어느 만큼 약해지면 버티지 못하고 빠르게 무너진다.</summary>
    private void Bore(List<Strand> group, float power)
    {
        // 여러 칸에 흩어져 있으면 가장 많이 파인 칸에 힘을 모은다.
        Strand strand = group[0];
        foreach (Strand other in group)
        {
            if (GetWorn(other) > GetWorn(strand)) strand = other;
        }
        float give = Mathf.InverseLerp(Rules.yieldAt, 1f, GetWorn(strand));
        power *= 1f + (Rules.rush - 1f) * give;
        if (strand.shelf != null) strand.shelf.Dig(strand.tile, power, strand.pressPoint);
        else strand.shell.Crack(power);
    }

    private void LeaveNode(Strand strand)
    {
        Vector2 position = strand.IsPressing ? strand.pressPoint : strand.position; // 벽 속에는 마디를 두지 않는다
        if (Vector2.Distance(position, strand.start) < 0.5f || root.trail.Exists(point => Vector2.Distance(point, position) < 0.3f)) return;
        AddNode(position);
        root.trail.Add(position);
    }

    private static KTH_Food FindFoodAt(Vector2 position)
    {
        KTH_FoodManager foods = KTH_FoodManager.Instance;
        if (foods == null) return null;
        foreach (KTH_Food food in foods.Foods)
        {
            if (food.Contains(position)) return food;
        }
        return null;
    }
}
