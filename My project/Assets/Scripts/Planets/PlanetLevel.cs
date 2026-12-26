using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>맵 안의 방 하나(직사각형). 좌표는 월드 단위다.</summary>
public class LevelRoom : IArea
{
    public char id;
    public RectInt cells;
    public Vector3 min, max;      // 바닥 네 귀퉁이의 최소·최대(y는 바닥)
    public float height;
    public bool pit;              // 바닥이 PitDepth만큼 꺼져 있다
    public Transform root;
    public readonly List<LevelDoor> doors = new List<LevelDoor>();
    public readonly List<Light> lamps = new List<Light>();
    /// <summary>벽면마다 붙은 것들. 카메라가 그 벽 너머로 물러나면 함께 감춘다.</summary>
    public readonly List<(Vector3 normal, Renderer[] parts)> sides = new List<(Vector3, Renderer[])>();

    /// <summary>하수인과 싸우는 큰 방인가.</summary>
    public bool Arena => cells.width * cells.height >= 60;

    public Vector3 Center => (min + max) * 0.5f;
    public Vector3 Size => max - min;

    public bool Contains(Vector3 p, float margin = 0f)
        => p.x >= min.x + margin && p.x <= max.x - margin && p.z >= min.z + margin && p.z <= max.z - margin;

    public Vector3 ClampedInside(Vector3 p, float margin)
    {
        p.x = Mathf.Clamp(p.x, Mathf.Min(min.x + margin, Center.x), Mathf.Max(max.x - margin, Center.x));
        p.z = Mathf.Clamp(p.z, Mathf.Min(min.z + margin, Center.z), Mathf.Max(max.z - margin, Center.z));
        return p;
    }

    /// <summary>방 안의 상대 위치(0~1, 0~1)를 바닥 위의 월드 위치로.</summary>
    public Vector3 At(float x01, float z01)
        => new Vector3(Mathf.Lerp(min.x, max.x, x01), min.y, Mathf.Lerp(min.z, max.z, z01));
}

/// <summary>
/// 글자 지도(<see cref="PlanetInfo.map"/>)로 실내 맵을 짓는다. 한 칸은 4m, 같은 글자의 직사각형이 방 하나다.
/// 벽·바닥·천장은 방마다 메시 하나로 합치고, 기둥·배관·조명 띠 같은 장식은 규칙대로 벽을 따라 붙인다.
/// 문은 지도에 적은 짝마다 하나씩, 맞닿은 벽의 가운데 칸에 낸다.
/// </summary>
public class PlanetLevel
{
    public const float CellMeters = 4f, DoorHeight = 3.2f, DoorWidth = 3f, PitDepth = 2.8f;
    private const float WallInset = 0.18f;   // 벽 안쪽 면이 칸 경계에서 들어온 깊이(m)

    public readonly PlanetInfo info;
    public readonly float K;
    public readonly Transform root;
    public readonly Dictionary<char, LevelRoom> rooms = new Dictionary<char, LevelRoom>();
    public readonly List<LevelDoor> doors = new List<LevelDoor>();

    private readonly Material _wall, _floor, _ceiling, _arena, _trim, _light, _pit;
    private readonly string _kit;   // 이 행성의 건축 조각 모음(없으면 장식 없이 짓는다)
    private readonly int _rows, _cols;
    private float Cell => CellMeters * K;

    public LevelRoom this[char id] => rooms[id];
    /// <summary>지금 씬의 맵(보스가 퍼즐·소품을 세울 때 쓴다).</summary>
    public static PlanetLevel Current { get; private set; }

    public PlanetLevel(PlanetInfo info, float k)
    {
        this.info = info;
        K = k;
        Current = this;
        root = new GameObject("Level_" + info.title).transform;
        _wall = Load("Wall_" + info.key);
        _floor = Load("Floor_" + info.key);
        _ceiling = Load("Ceil_" + info.key);
        _arena = Load("BossFloor_" + info.key);
        _kit = "arch_" + info.key;
        _trim = Load("Trim_" + info.key);
        _light = Load("Light_" + info.key);
        if (info.pits != "") _pit = Load("Pit_" + info.key);
        _rows = info.map.Length;
        _cols = info.map[0].Length;

        FindRooms();
        PlaceDoors();
        foreach (var r in rooms.Values) BuildRoom(r);
        foreach (var r in rooms.Values) AddLamps(r);
        foreach (var r in rooms.Values) Furnish(r);
    }

    private static Material Load(string name)
    {
        var m = Resources.Load<Material>("Planets/Materials/" + name);
        if (m == null) Debug.LogError($"[Level] Resources/Planets/Materials/{name} 재질이 없습니다. Tools/TPS/게임 흐름/8번 메뉴를 실행하세요.");
        return m;
    }

    // ---------- 배치 ----------

    private void FindRooms()
    {
        for (int z = 0; z < _rows; z++)
            for (int x = 0; x < _cols; x++)
            {
                char c = info.map[z][x];
                if (c == '.' || rooms.ContainsKey(c)) continue;
                int w = 1, h = 1;
                while (x + w < _cols && info.map[z][x + w] == c) w++;
                while (z + h < _rows && info.map[z + h][x] == c) h++;
                var r = new LevelRoom { id = c, cells = new RectInt(x, z, w, h) };
                // 지도의 위쪽이 북쪽(+Z)이다
                r.min = new Vector3(x, 0f, -(z + h)) * Cell;
                r.max = new Vector3(x + w, 0f, -z) * Cell;
                r.height = (info.heights.TryGetValue(c, out float height) ? height : 3.8f) * K;
                r.pit = info.pits.IndexOf(c) >= 0;
                r.root = new GameObject("Room_" + c).transform;
                r.root.SetParent(root, false);
                rooms.Add(c, r);
            }
    }

    private void PlaceDoors()
    {
        foreach (string pair in info.doors.Split(' '))
        {
            LevelRoom a = rooms[pair[0]], b = rooms[pair[1]];
            var spots = new List<(Vector3 pos, Vector3 dir)>();   // 맞닿은 칸마다 경계의 가운데와 a→b 방향
            var ra = a.cells;
            for (int x = ra.xMin; x < ra.xMax; x++)
            {
                if (b.cells.Contains(new Vector2Int(x, ra.yMin - 1))) spots.Add((Edge(x + 0.5f, ra.yMin), Vector3.forward));
                if (b.cells.Contains(new Vector2Int(x, ra.yMax))) spots.Add((Edge(x + 0.5f, ra.yMax), Vector3.back));
            }
            for (int z = ra.yMin; z < ra.yMax; z++)
            {
                if (b.cells.Contains(new Vector2Int(ra.xMin - 1, z))) spots.Add((Edge(ra.xMin, z + 0.5f), Vector3.left));
                if (b.cells.Contains(new Vector2Int(ra.xMax, z))) spots.Add((Edge(ra.xMax, z + 0.5f), Vector3.right));
            }
            var (pos, dir) = spots[spots.Count / 2];
            var door = LevelDoor.Create(this, a, b, pos, dir);
            doors.Add(door);
            a.doors.Add(door);
            b.doors.Add(door);
        }
    }

    private Vector3 Edge(float x, float z) => new Vector3(x, 0f, -z) * Cell;

    public LevelDoor Door(char a, char b) => doors.Find(d => (d.a.id == a && d.b.id == b) || (d.a.id == b && d.b.id == a));

    public LevelRoom RoomAt(Vector3 p)
    {
        foreach (var r in rooms.Values) if (r.Contains(p)) return r;
        return null;
    }

    /// <summary>from에서 to까지 문을 거쳐 가는 길(잠긴 문도 지난다 — 목표 방향을 알려 주는 용도다).</summary>
    public List<Vector3> Path(Vector3 from, Vector3 to)
    {
        var path = new List<Vector3> { from };
        LevelRoom start = RoomAt(from), goal = RoomAt(to);
        if (start != null && goal != null && start != goal)
        {
            var came = new Dictionary<LevelRoom, LevelDoor> { [start] = null };
            var queue = new Queue<LevelRoom>();
            queue.Enqueue(start);
            while (queue.Count > 0 && !came.ContainsKey(goal))
            {
                var r = queue.Dequeue();
                foreach (var d in r.doors)
                {
                    var next = d.Other(r);
                    if (came.ContainsKey(next)) continue;
                    came[next] = d;
                    queue.Enqueue(next);
                }
            }
            if (came.ContainsKey(goal))
            {
                var back = new List<Vector3>();
                for (var r = goal; came[r] != null; r = came[r].Other(r)) back.Add(came[r].transform.position);
                back.Reverse();
                path.AddRange(back);
            }
        }
        path.Add(to);
        return path;
    }

    /// <summary>
    /// 적이 from에서 to로 갈 때 다음에 디딜 자리. 다른 방이면 열 수 있는 문을 찾아 그 너머를 가리킨다.
    /// 잠기거나 봉쇄된 문, 바닥이 꺼진 방으로는 가지 않는다. 길이 없으면 from을 그대로 돌려준다.
    /// </summary>
    public Vector3 NextStep(Vector3 from, Vector3 to, float k, out bool crossing)
    {
        crossing = false;
        LevelRoom start = RoomAt(from), goal = RoomAt(to);
        if (start == null || goal == null || start == goal) return to;
        crossing = true;
        // 플레이어 쪽에서 거꾸로 훑어, 내 방에 닿은 첫 문이 지나갈 문이다
        var seen = new HashSet<LevelRoom> { goal };
        var queue = new Queue<LevelRoom>();
        queue.Enqueue(goal);
        while (queue.Count > 0)
        {
            var r = queue.Dequeue();
            if (r.pit) continue;
            foreach (var d in r.doors)
            {
                var next = d.Other(r);
                if (d.Shut || next.pit || !seen.Add(next)) continue;
                if (next != start) { queue.Enqueue(next); continue; }
                Vector3 outward = d.transform.forward * (d.a == start ? 1f : -1f), rel = from - d.transform.position;
                rel.y = 0f;
                float along = -Vector3.Dot(rel, outward), side = (rel + outward * along).magnitude;
                // 문 옆에 붙어 있으면 먼저 문 앞으로 나온다
                return d.transform.position + outward * (along < 1.4f * k && side > 0.8f * k ? -1.5f : 1.5f) * k;
            }
        }
        return from;
    }

    /// <summary>from에 선 적이 next로 한 걸음 옮길 때의 실제 자리 — 방 안이거나, 열린 문의 폭 안이다.</summary>
    public Vector3 Walkable(Vector3 from, Vector3 next, float margin)
    {
        LevelRoom room = RoomAt(from) ?? RoomAt(next);
        if (room == null) return next;
        foreach (var d in room.doors)
        {
            if (!d.IsOpen) continue;
            Vector3 dir = d.transform.forward, across = d.transform.right, rel = next - d.transform.position;
            float along = Vector3.Dot(rel, dir), side = Vector3.Dot(rel, across), half = DoorWidth * 0.5f * K - margin * 0.7f;
            if (Mathf.Abs(along) > margin + 0.1f * K || Mathf.Abs(side) > DoorWidth * 0.5f * K) continue;
            return next + across * (Mathf.Clamp(side, -half, half) - side);
        }
        return room.ClampedInside(next, margin);
    }

    // ---------- 벽 너머 카메라 ----------

    private readonly HashSet<Renderer> _cut = new HashSet<Renderer>();
    private Vector3Int _cutKey;
    private int _cutDoors;

    /// <summary>
    /// 플레이어가 벽에 등을 대면 카메라는 벽 너머에서 방 안을 들여다본다. 벽면은 방 쪽에서만 보이는 한 겹이라
    /// 저절로 비치고, 그 벽에 붙은 장식과 카메라가 들어간 옆방만 감추면 된다. 방 안에 있으면 모두 되돌린다.
    /// 화면 한가운데의 광선이 방 안으로 들어서는 거리를 돌려준다(방 안이면 0).
    /// </summary>
    public float CutAway(Vector3 eye, Vector3 forward, Vector3 player)
    {
        LevelRoom room = RoomAt(player);
        float edge = WallInset * K;
        if (room == null || room.Contains(eye, edge)) { Cut(null, Vector3Int.zero, eye); return 0f; }
        var side = new Vector3Int(eye.x < room.min.x + edge ? -1 : eye.x > room.max.x - edge ? 1 : 0, room.id, eye.z < room.min.z + edge ? -1 : eye.z > room.max.z - edge ? 1 : 0);
        Cut(room, side, eye);
        float enter = 0f;
        for (int a = 0; a < 3; a += 2)
        {
            if (Mathf.Abs(forward[a]) < 1e-3f || side[a] == 0) continue;
            enter = Mathf.Max(enter, ((side[a] < 0 ? room.min[a] + edge : room.max[a] - edge) - eye[a]) / forward[a]);
        }
        return enter;
    }

    private void Cut(LevelRoom room, Vector3Int key, Vector3 eye)
    {
        int open = 0;
        if (room != null) for (int i = 0; i < room.doors.Count; i++) if (room.doors[i].IsOpen) open |= 1 << i;
        if (key == _cutKey && open == _cutDoors) return;
        _cutKey = key;
        _cutDoors = open;
        foreach (var r in _cut) if (r != null) r.forceRenderingOff = false;
        _cut.Clear();
        if (room == null) return;
        foreach (var (n, parts) in room.sides)
            if (n.x * key.x > 0.5f || n.z * key.z > 0.5f) foreach (var p in parts) if (p != null) _cut.Add(p);
        foreach (var other in rooms.Values)
        {
            if (other == room) continue;
            // 열린 문 너머로 보이는 방은 남긴다. 단, 카메라가 물러난 쪽의 방은 감춘다
            Vector3 d = other.Center - room.Center;
            bool behind = key.x * d.x > 0f && Mathf.Abs(d.x) > (room.Size.x + other.Size.x) * 0.49f || key.z * d.z > 0f && Mathf.Abs(d.z) > (room.Size.z + other.Size.z) * 0.49f;
            if (!behind && room.doors.Exists(x => x.IsOpen && x.Other(room) == other)) continue;
            foreach (var r in other.root.GetComponentsInChildren<Renderer>()) _cut.Add(r);
        }
        // 다른 방의 문과 소품, 그리고 카메라 쪽 벽의 문
        foreach (var d in doors)
        {
            Vector3 off = d.transform.position - room.Center;
            bool near = key.x * off.x > room.Size.x * 0.45f || key.z * off.z > room.Size.z * 0.45f;
            if (near || !room.doors.Contains(d)) foreach (var r in d.GetComponentsInChildren<Renderer>()) _cut.Add(r);
        }
        var dressing = root.Find("Dressing");
        if (dressing != null)
            foreach (Transform t in dressing)
                if (!room.Contains(t.position)) foreach (var r in t.GetComponentsInChildren<Renderer>()) _cut.Add(r);
        foreach (var r in _cut) r.forceRenderingOff = true;
    }

    /// <summary>씬을 떠날 때 부른다 — 다음 씬의 적이 지난 행성의 맵을 보지 않게.</summary>
    public void Close()
    {
        if (Current == this) Current = null;
    }

    // ---------- 방 짓기 ----------

    private class Part
    {
        public readonly List<Vector3> v = new List<Vector3>();
        public readonly List<Vector3> n = new List<Vector3>();
        public readonly List<Vector2> uv = new List<Vector2>();
        public readonly List<int> t = new List<int>();

        /// <summary>네 점(안쪽에서 볼 때 시계 방향)으로 된 면. UV는 3m마다 한 번 되풀이된다.</summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 uvA, Vector2 uvC)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            Vector3 normal = Vector3.Cross(b - a, c - a).normalized;
            for (int j = 0; j < 4; j++) n.Add(normal);
            uv.Add(uvA); uv.Add(new Vector2(uvA.x, uvC.y)); uv.Add(uvC); uv.Add(new Vector2(uvC.x, uvA.y));
            t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3);
        }

        /// <summary>세 축의 절반 길이로 주는 상자.</summary>
        public void Box(Vector3 center, Vector3 right, Vector3 up, Vector3 fwd)
        {
            if (Vector3.Dot(Vector3.Cross(up, right), fwd) > 0f) right = -right;   // 축 순서가 뒤집혀 오면 면이 안쪽을 본다
            void Face(Vector3 o, Vector3 u, Vector3 w) => Quad(center + o - u - w, center + o - u + w, center + o + u + w, center + o + u - w, Vector2.zero, Vector2.one);
            Face(fwd, -right, up);
            Face(-fwd, right, up);
            Face(right, fwd, up);
            Face(-right, -fwd, up);
            Face(up, right, fwd);
            Face(-up, right, -fwd);
        }
    }

    private void BuildRoom(LevelRoom r)
    {
        Part wall = new Part(), floor = new Part(), pit = new Part(), trim = new Part(), ceiling = new Part();
        float w = r.Size.x, d = r.Size.z, h = r.height, y = r.min.y;
        float tile = 1f / (3f * K);

        float sink = r.pit ? PitDepth * K : 0f;
        Vector3 A = r.min, B = new Vector3(r.min.x, y, r.max.z), C = r.max, D = new Vector3(r.max.x, y, r.min.z);
        Vector3 low = Vector3.down * sink;
        float span = r.Arena ? tile * 0.5f : tile;
        (r.pit ? pit : floor).Quad(A + low, B + low, C + low, D + low, new Vector2(A.x, A.z) * span, new Vector2(C.x, C.z) * span);
        Vector3 up = Vector3.up * h;
        float broad = tile * 0.55f;   // 천장과 보스방 바닥은 무늬가 커서 넓게 편다
        ceiling.Quad(A + up, D + up, C + up, B + up, new Vector2(A.x, A.z) * broad, new Vector2(C.x, C.z) * broad);

        // 네 벽: 바깥 방향 n, 벽을 따라가는 방향 s
        void Wall(Vector3 start, Vector3 s, Vector3 n, int count)
        {
            Part own = new Part(), strip = new Part();
            Side(r, wall, own, strip, start, s, n, count);
            r.sides.Add((n, new[] { Emit(r.root, "WallTrim", own, _trim), Emit(r.root, "Light", strip, _light) }));
        }
        Wall(new Vector3(r.min.x, y, r.max.z), Vector3.right, Vector3.forward, r.cells.width);
        Wall(new Vector3(r.max.x, y, r.min.z), Vector3.left, Vector3.back, r.cells.width);
        Wall(new Vector3(r.max.x, y, r.max.z), Vector3.back, Vector3.right, r.cells.height);
        Wall(new Vector3(r.min.x, y, r.min.z), Vector3.forward, Vector3.left, r.cells.height);

        Beams(r, trim);

        Emit(r.root, "Wall", wall, _wall);
        Emit(r.root, "Ceiling", ceiling, _ceiling);
        Emit(r.root, "Floor", floor, r.Arena ? _arena : _floor);
        Emit(r.root, "Trim", trim, _trim);
        if (r.pit) Emit(r.root, "Pit", pit, _pit);

        Block(r.root, "FloorBlock", r.Center + low + Vector3.down * 0.5f * K, new Vector3(w, K, d));
        Block(r.root, "CeilingBlock", r.Center + Vector3.up * (h + 0.5f * K), new Vector3(w, K, d));
    }

    /// <summary>천장 구조. 행성마다 짓는 방식이 달라 같은 크기의 방도 다르게 보인다.</summary>
    private void Beams(LevelRoom r, Part trim)
    {
        float w = r.Size.x, d = r.Size.z, h = r.height;
        bool alongX = w >= d;
        int count = alongX ? r.cells.width : r.cells.height;
        Vector3 run = alongX ? Vector3.right : Vector3.forward, across = alongX ? Vector3.forward : Vector3.right, up = Vector3.up;
        float half = (alongX ? d : w) * 0.5f - WallInset * K;
        // 이어진 두 점 사이를 잇는 각목
        void Bar(Vector3 a, Vector3 b, float thick, float deep)
        {
            Vector3 f = (b - a) * 0.5f, side = Vector3.Cross(up, f).normalized;
            if (side.sqrMagnitude < 0.1f) side = run;
            trim.Box((a + b) * 0.5f, side * thick * K, Vector3.Cross(f, side).normalized * deep * K, f);
        }

        for (int i = 1; i < count; i++)   // 한 칸짜리 통로에는 들보가 없다
        {
            Vector3 mid = r.Center + run * (i * Cell - (alongX ? w : d) * 0.5f) + up * h;
            switch (info.key)
            {
                case "verdia":   // 온실: 벽에서 휘어 올라가 만나는 갈빗대
                    const int Steps = 10;
                    float rise = Mathf.Min(h * 0.38f, half * 0.8f);
                    Vector3 P(int k)
                    {
                        float t = -1f + 2f * k / Steps;
                        return mid + across * t * half - up * (rise * (1f - Mathf.Sqrt(Mathf.Max(0f, 1f - t * t))) + 0.1f * K);
                    }
                    for (int k = 0; k < Steps; k++) Bar(P(k), P(k + 1), 0.09f, 0.13f);
                    break;

                case "ignis":   // 제련소: 두꺼운 강철 들보와 그 위를 달리는 기중기 레일
                    Bar(mid - across * half - up * 0.28f * K, mid + across * half - up * 0.28f * K, 0.26f, 0.05f);
                    Bar(mid - across * half - up * 0.16f * K, mid + across * half - up * 0.16f * K, 0.07f, 0.16f);
                    break;

                case "rubra":   // 갱도: 버팀목과 비스듬한 받침
                    Bar(mid - across * half - up * 0.2f * K, mid + across * half - up * 0.2f * K, 0.17f, 0.2f);
                    foreach (float s in new[] { -1f, 1f })
                    {
                        float reach = Mathf.Min(1.1f * K, half * 0.5f);
                        Bar(mid + across * s * half - up * Mathf.Min(1.5f * K, h * 0.4f), mid + across * s * (half - reach) - up * 0.3f * K, 0.11f, 0.11f);
                    }
                    break;

                case "glacia":   // 기록 보관소: 엇갈린 가는 뼈대
                    Bar(mid - across * half - up * 0.12f * K, mid + across * half - up * 0.12f * K, 0.08f, 0.12f);
                    if (i < count - 1)
                    {
                        Bar(mid - across * half - up * 0.1f * K, mid + run * Cell + across * half - up * 0.1f * K, 0.05f, 0.08f);
                        Bar(mid + across * half - up * 0.1f * K, mid + run * Cell - across * half - up * 0.1f * K, 0.05f, 0.08f);
                    }
                    break;

                default:
                    Bar(mid - across * half - up * 0.16f * K, mid + across * half - up * 0.16f * K, 0.16f, 0.16f);
                    break;
            }
        }
        if (info.key == "ignis")
            foreach (float s in new[] { -0.42f, 0.42f })
            {
                Vector3 rail = r.Center + across * s * half * 2f + up * (h - 0.45f * K), len = run * ((alongX ? w : d) * 0.5f - WallInset * K);
                Bar(rail - len, rail + len, 0.09f, 0.14f);
            }
    }

    /// <summary>
    /// 행성마다 다른 건축 조각을 붙인다 — 벽감과 기둥, 통로의 아치, 천장에 매달린 것, 보스방의 상징물.
    /// 조명 띠가 있는 칸은 비워 두어 벽이 숨을 쉬게 한다.
    /// </summary>
    private void Furnish(LevelRoom r)
    {
        if (!Kit.Has("WallBay_0", _kit)) return;
        float inset = WallInset * K;
        bool corridor = r.cells.width == 1 || r.cells.height == 1;

        Transform Place(string part, Vector3 at, Vector3 facing, Vector3 scale)
        {
            var t = Kit.Anchor(part, r.root, at, Quaternion.LookRotation(facing).eulerAngles.y);
            Kit.Spawn(part, t, K, Vector3.one, _kit);
            t.localScale = scale;
            return t;
        }

        if (corridor)
        {
            // 좁은 통로: 칸 경계마다 아치
            bool alongX = r.cells.width > r.cells.height;
            int n = Mathf.Max(r.cells.width, r.cells.height);
            Vector3 run = alongX ? Vector3.right : Vector3.forward;
            for (int i = 1; i < n; i++)
                Place("Arch", r.Center + run * (i - n * 0.5f) * Cell, run, new Vector3((CellMeters - 2f * WallInset) / 4f, Mathf.Min(r.height / K, 3.8f) / 3.4f, 1f));
            return;
        }

        float tall = r.Arena ? 2.2f : 1f;   // 보스방은 벽이 높아 벽감도 크게 세운다
        foreach (var (n, start, s, count) in new[]
        {
            (Vector3.forward, new Vector3(r.min.x, 0f, r.max.z), Vector3.right, r.cells.width),
            (Vector3.back, new Vector3(r.max.x, 0f, r.min.z), Vector3.left, r.cells.width),
            (Vector3.right, new Vector3(r.max.x, 0f, r.max.z), Vector3.back, r.cells.height),
            (Vector3.left, new Vector3(r.min.x, 0f, r.min.z), Vector3.forward, r.cells.height),
        })
        {
            var made = new List<Renderer>();
            // 상징물은 문이 없는 벽 가운데, 들어오는 문의 맞은편을 먼저 고른다
            bool shrine = r.Arena && r.doors.Count > 0 && Vector3.Dot((r.doors[0].transform.position - r.Center).normalized, n) < -0.8f;
            for (int i = 0; i < count; i++)
            {
                Vector3 at = start + s * (i + 0.5f) * Cell - n * inset;
                if (r.pit || r.doors.Exists(d => (d.transform.position - at).magnitude < 2.4f * K)) continue;
                if (shrine && Mathf.Abs(i + 0.5f - count * 0.5f) < 1.6f) continue;
                if ((i + r.id) % 2 == 0 && !r.Arena) continue;
                var bay = Place("WallBay_" + (i * 2 + r.id + (int)(n.x + n.z * 2f) + 9) % 3, at, -n, new Vector3(1f, tall, 1f));
                made.AddRange(bay.GetComponentsInChildren<Renderer>());
            }
            if (shrine)
            {
                var mark = Place("Landmark", start + s * count * 0.5f * Cell - n * inset, -n, Vector3.one * 1.5f);
                made.AddRange(mark.GetComponentsInChildren<Renderer>());
                Block(r.root, "LandmarkBlock", mark.position - n * 0.9f * K + Vector3.up * 2f * K, Abs(s) * 6f * K + Vector3.up * 4f * K + Abs(n) * 1.8f * K);
                Kit.Lamp(mark, new Vector3(0f, 3f, 3.4f), info.accent, 16f, 30f, K);
            }
            if (made.Count > 0) r.sides.Add((n, made.ToArray()));
        }

        // 네 귀퉁이의 기둥
        float corner = inset + 0.5f * K;
        foreach (var (x, z) in new[] { (0, 0), (0, 1), (1, 0), (1, 1) })
        {
            Vector3 at = new Vector3(x == 0 ? r.min.x + corner : r.max.x - corner, 0f, z == 0 ? r.min.z + corner : r.max.z - corner);
            if (r.pit || r.doors.Exists(d => (d.transform.position - at).magnitude < 2.4f * K)) continue;
            var column = Place("Column", at, new Vector3(x == 0 ? 1f : -1f, 0f, 0f), new Vector3(1f, r.height / K / 3.4f, 1f));
            Block(r.root, "ColumnBlock", at + Vector3.up * r.height * 0.5f, new Vector3(0.8f * K, r.height, 0.8f * K));
            var parts = column.GetComponentsInChildren<Renderer>();
            r.sides.Add((x == 0 ? Vector3.left : Vector3.right, parts));
            r.sides.Add((z == 0 ? Vector3.back : Vector3.forward, parts));
        }

        // 천장에 매달린 것 — 등과 겹치지 않게 칸 모서리에 건다
        for (int x = 1; x < r.cells.width; x++)
            for (int z = 1; z < r.cells.height; z++)
            {
                if ((x * 5 + z * 3 + r.id) % 3 != 0) continue;
                float big = Mathf.Clamp(r.height / K / 4.2f, 0.9f, 2.4f);
                Place("Hang_" + (x + z) % 2, new Vector3(r.min.x + x * Cell, r.height - 0.2f * K, r.min.z + z * Cell), Quaternion.Euler(0f, (x * 97 + z * 41) % 360, 0f) * Vector3.forward, Vector3.one * big);
            }
    }

    /// <summary>벽 한 면. 문이 난 칸은 문 위쪽만 막는다.</summary>
    private void Side(LevelRoom r, Part wall, Part trim, Part light, Vector3 start, Vector3 s, Vector3 n, int count)
    {
        float inset = WallInset * K, h = r.height, sink = r.pit ? PitDepth * K : 0f, tile = 1f / (3f * K);
        Vector3 up = Vector3.up;
        int run = -1;   // 막힌 구간의 시작 칸

        void Close(int end)
        {
            if (run < 0) return;
            Vector3 a = start + s * run * Cell, b = start + s * end * Cell;
            float len = (end - run) * Cell;
            Block(r.root, "WallBlock", (a + b) * 0.5f + up * (h - sink) * 0.5f - n * (inset - 0.5f * K), Abs(s) * len + up * (h + sink) + Abs(n) * K);
            run = -1;
        }

        for (int i = 0; i < count; i++)
        {
            Vector3 a = start + s * i * Cell - n * inset, b = a + s * Cell, mid = (a + b) * 0.5f;
            bool open = doors.Exists(d => (d.transform.position - (mid + n * inset)).sqrMagnitude < 0.01f * Cell * Cell && (d.a == r || d.b == r));
            float bottom = open ? DoorHeight * K : 0f;
            float u = Vector3.Dot(a, s) * tile;
            wall.Quad(a + up * bottom, a + up * h, b + up * h, b + up * bottom, new Vector2(u, bottom * tile), new Vector2(u + Cell * tile, h * tile));

            if (r.pit)
            {
                // 꺼진 바닥까지 이어지는 갱 벽
                wall.Quad(a - up * sink, a, b, b - up * sink, new Vector2(u, -sink * tile), new Vector2(u + Cell * tile, 0f));
                if (open) Block(r.root, "PitWall", mid - up * sink * 0.5f + n * 0.5f * K, Abs(s) * Cell + up * sink + Abs(n) * K);
            }

            if (open)
            {
                Close(i);
                Block(r.root, "Lintel", mid + up * (h + bottom) * 0.5f - n * (-0.5f * K), Abs(s) * Cell + up * (h - bottom) + Abs(n) * K);
                // 문틀 옆 벽 조각과 문턱 위 면 — 두 방의 벽 사이 틈이 비쳐 보이지 않게
                float jamb = (CellMeters - DoorWidth) * 0.5f * K;
                foreach (float side in new[] { -1f, 1f })
                {
                    Vector3 c = mid + s * side * (Cell - jamb) * 0.5f + up * bottom * 0.5f + n * inset * 0.5f;
                    trim.Box(c, s * jamb * 0.5f, up * bottom * 0.5f, n * inset * 0.5f);
                    Block(r.root, "Jamb", c, Abs(s) * jamb + up * bottom + Abs(n) * inset);
                }
                trim.Box(mid + up * (bottom + 0.06f * K) + n * inset * 0.5f, s * Cell * 0.5f, up * 0.06f * K, n * (inset * 0.5f + 0.04f * K));
            }
            else
            {
                if (run < 0) run = i;
                // 걸레받이와 배관, 눈높이 조명 띠
                if (!r.pit) trim.Box(mid + up * 0.14f * K - n * 0.03f * K, s * Cell * 0.5f, up * 0.14f * K, n * 0.05f * K);
                trim.Box(mid + up * (h - 0.62f * K) - n * 0.07f * K, s * Cell * 0.5f, up * 0.07f * K, n * 0.07f * K);
                trim.Box(mid + up * (h - 0.82f * K) - n * 0.05f * K, s * Cell * 0.5f, up * 0.04f * K, n * 0.05f * K);
                if ((i + r.id) % 2 == 0) light.Box(mid + up * 2.55f * K - n * 0.015f * K, s * 0.95f * K, up * 0.025f * K, n * 0.02f * K);
            }

            // 칸마다 기둥 — 벽 두께감과 거리감을 준다
            if (i > 0) trim.Box(a + up * h * 0.5f - n * 0.05f * K, s * 0.16f * K, up * h * 0.5f, n * 0.09f * K);
        }
        Close(count);
    }

    private static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

    private static void Block(Transform parent, string name, Vector3 center, Vector3 size)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = center;
        go.AddComponent<BoxCollider>().size = size;
    }

    private static Renderer Emit(Transform parent, string name, Part p, Material mat)
    {
        if (p.v.Count == 0) return null;
        var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
        mesh.SetVertices(p.v);
        mesh.SetNormals(p.n);
        mesh.SetUVs(0, p.uv);
        mesh.SetTriangles(p.t, 0);
        mesh.RecalculateBounds();
        mesh.RecalculateTangents();
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        return mr;
    }

    // ---------- 조명 ----------

    private void AddLamps(LevelRoom r)
    {
        // 큰 방일수록 등을 늘리되, 빛 사이에 어두운 틈이 남게 한다
        int nx = Mathf.Max(1, Mathf.RoundToInt(r.cells.width / 2.6f)), nz = Mathf.Max(1, Mathf.RoundToInt(r.cells.height / 2.6f));
        for (int x = 0; x < nx; x++)
            for (int z = 0; z < nz; z++)
            {
                Vector3 p = r.At((x + 0.5f) / nx, (z + 0.5f) / nz) + Vector3.up * (r.height - 0.45f * K);
                var go = new GameObject("Lamp");
                go.transform.SetParent(r.root, false);
                go.transform.position = p;
                var l = go.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = (x * 2 + z * 3 + r.id) % 3 == 0 ? info.lamp2 : info.lamp;
                l.range = Mathf.Max(9f * K, r.height + 5.5f * K);
                l.intensity = LampPower(r) * 1.7f;
                l.shadows = LightShadows.None;
                r.lamps.Add(l);

                var bulb = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.Destroy(bulb.GetComponent<Collider>());
                bulb.name = "Bulb";
                bulb.transform.SetParent(go.transform, false);
                bulb.transform.localPosition = Vector3.up * 0.2f * K;
                bulb.transform.localScale = new Vector3(1.3f, 0.07f, 0.35f) * K;
                bulb.GetComponent<Renderer>().sharedMaterial = _light;

                go.AddComponent<LampFlicker>().Init(l, bulb.GetComponent<Renderer>(), (r.id * 7 + x * 3 + z * 5) % 4 == 0);
            }
    }

    /// <summary>빛의 세기는 거리 제곱에 반비례하므로, 축소된 이 월드의 크기만큼 함께 줄인다.</summary>
    private float LampPower(LevelRoom r)
    {
        float m = r.height / K;
        return 0.9f * m * m * K * K * 1.1f;
    }
}

/// <summary>천장 등. 고장 난 등은 가끔 깜빡이고, 방이 정전되거나 봉쇄되면 색이 바뀐다.</summary>
public class LampFlicker : MonoBehaviour
{
    private Light _light;
    private Renderer _bulb;
    private float _power, _seed, _nextCheck;
    private Color _color;
    private bool _broken;

    /// <summary>1 = 평소, 0 = 정전.</summary>
    public float Level { get; set; } = 1f;
    /// <summary>봉쇄 중에는 붉은 비상등이 된다.</summary>
    public bool Alarm { get; set; }

    public void Init(Light light, Renderer bulb, bool broken)
    {
        _light = light;
        _bulb = bulb;
        _power = light.intensity;
        _color = light.color;
        _broken = broken;
        _seed = Random.value * 100f;
    }

    private void Update()
    {
        if (Time.time >= _nextCheck)
        {
            // 먼 방의 등은 아예 끈다
            _nextCheck = Time.time + 0.4f + _seed * 0.002f;
            var cam = Camera.main;
            bool near = cam == null || (cam.transform.position - transform.position).sqrMagnitude < Mathf.Pow(_light.range * 3.2f, 2f);
            _light.enabled = near;
        }
        float f = Level;
        if (Alarm) f *= 0.55f + 0.45f * Mathf.Sin(Time.time * 5f);
        else if (_broken && Mathf.PerlinNoise(_seed, Time.time * 1.7f) > 0.62f) f *= Mathf.PerlinNoise(_seed + 9f, Time.time * 22f) > 0.5f ? 1f : 0.15f;
        _light.color = Alarm ? new Color(1f, 0.16f, 0.1f) : _color;
        _light.intensity = _power * f;
        _bulb.enabled = f > 0.12f;
    }
}
