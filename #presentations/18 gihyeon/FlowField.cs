using System.Collections.Generic;
using UnityEngine;

namespace ZomboidMobile.Battle.Character
{
    /// <summary>
    /// 좀비가 건물을 <b>돌아서</b> 플레이어에게 오게 하는 길 안내.
    ///
    /// <para>
    /// 전에는 좀비가 플레이어 쪽으로 직선으로만 걸었다. 벽에 닿으면
    /// <see cref="ObstacleField"/> 가 벽을 따라 미끄러뜨려 주는데, 건물이 ㄱ자로
    /// 꺾인 <b>안쪽 모서리</b>에서는 미끄러질 방향이 없어서 그 자리에 붙어 멈췄다.
    /// 그래서 상당수가 아예 도달하지 못했다.
    /// </para>
    ///
    /// <para>
    /// <b>방식: 플레이어에서 물을 흘려보낸다.</b>
    /// 구역을 1m 격자로 나누고 플레이어 자리에서 물을 퍼뜨린다. 물은 벽을 못 넘으니
    /// 돌아서 퍼진다. 그러면 칸마다 "플레이어까지 몇 걸음"이 적히고, 좀비는
    /// 자기 칸 주변에서 <b>가장 작은 숫자</b>로 한 발 옮기면 저절로 건물을 돌아온다.
    /// </para>
    ///
    /// <para>
    /// <b>왜 각자 길을 찾게 하지 않는가.</b> 좀비 30마리가 각자 길찾기를 돌리면
    /// 폰이 못 버틴다. 그런데 목표가 <b>전부 같은 한 사람</b>이라, 계산을 한 번 하고
    /// 30마리가 나눠 읽으면 된다. 30배 싸다. 플레이어가 칸을 옮길 때만 다시 계산한다.
    /// </para>
    ///
    /// <para>
    /// <b>여기는 방향만 알려준다. 벽을 막는 것은 여전히 <see cref="ObstacleField"/> 다.</b>
    /// 그래서 격자는 실제 몸(0.45m)보다 좁게(<see cref="CLEARANCE"/>) 재도 된다 —
    /// 넉넉하게 재면 문이 통째로 막힌 것으로 계산되어 좀비가 건물에 못 들어간다.
    /// 좁게 재서 "지나갈 수 있다"고 알려주고, 실제로 문틀에 스치는 것은 벽 처리가 받는다.
    /// </para>
    ///
    /// <para>
    /// <b>한계: 1층만 안내한다.</b> 격자가 평면이라 층을 구분하지 못한다.
    /// 위층 벽은 높이 차로 걸러지므로 1층 길은 정확하지만, 위층에 있는 좀비는
    /// 안내를 못 받아 직선으로 걷는다(지금과 같다). 계단을 찾아 올라오게 하려면
    /// 층마다 격자를 따로 만들어야 하는데, 그건 필요해질 때 하면 된다.
    /// </para>
    /// </summary>
    public static class FlowField
    {
        /// <summary>격자 한 칸의 크기(m).</summary>
        private const float CELL = 1f;

        /// <summary>
        /// 벽에서 이만큼 안쪽까지 막힌 것으로 본다(m).
        ///
        /// 실제 몸(0.45)보다 <b>일부러 작게</b> 잡았다. 몸 크기로 재면 폭 3m 문도
        /// 양옆이 막혀 통로가 사라지고, 좀비가 건물에 아예 못 들어간다.
        /// 여기는 방향만 정하는 곳이므로 조금 낙관적으로 재고, 실제 충돌은 벽 처리에 맡긴다.
        /// </summary>
        private const float CLEARANCE = 0.45f;

        /// <summary>격자를 벽 범위보다 이만큼 넓게 잡는다(m). 벽 밖 빈 땅도 걸어야 한다.</summary>
        private const float MARGIN = 14f;

        /// <summary>
        /// 플레이어에서 이 칸 수까지만 물을 흘린다. 멀리 있는 좀비는 직선으로 와도 된다.
        ///
        /// <para>
        /// <b>48 → 64 로 늘렸다.</b> 이 값이 곧 좀비가 추격을 포기하는 거리다
        /// (<c>ZombieState_Chase.LEASH</c> = 이 범위 − 4m). 48 칸이면 44m 인데,
        /// 웨이브가 34m 밖에서 나오는 구간에서는 여유가 10m 뿐이라
        /// <b>도착하기도 전에 포기</b>했다. 플레이어가 2.5배 빨라 조금만
        /// 물러나도 그 10m 는 사라진다.
        /// </para>
        ///
        /// <para>
        /// 늘린 만큼 격자가 커져 매 프레임 계산이 는다(48² → 64², 약 1.8배).
        /// 그래도 이쪽을 택한 것은, 안 늘리면 <b>멀리서 스폰한다는 설계 자체가
        /// 헛돌기</b> 때문이다 — 오지 않는 좀비는 없는 것과 같다.
        /// </para>
        /// </summary>
        private const int MAX_FLOOD = 64;

        /// <summary>
        /// 길찾기가 실제로 닿는 거리(m). <b>쫓아도 되는 거리</b>의 기준이 된다.
        ///
        /// <para>
        /// 이 밖에 있는 좀비는 길을 물어도 답을 못 받아 <b>직선으로 걷다 건물에
        /// 처박힌다.</b> 그러느니 아예 안 쫓는 편이 낫다 — 쫓는 거리를 여기에
        /// 맞춰 두면 「쫓는 놈은 반드시 길을 안다」가 보장된다.
        /// </para>
        /// </summary>
        public static float FloodRange => MAX_FLOOD * CELL;

        /// <summary>벽이 있는지 재는 높이(m). 발밑에서 재면 문턱에 걸린다.</summary>
        private const float SAMPLE_HEIGHT = 0.6f;

        /// <summary>격자가 이보다 커지면 만들지 않는다. 잘못된 범위로 메모리를 먹는 것을 막는다.</summary>
        private const int MAX_CELLS = 360 * 360;

        private static bool[] _blocked;
        private static int[] _dist;

        /// <summary>이 칸의 <see cref="_dist"/> 가 이번 계산에서 채워진 것인가. 배열을 매번 비우지 않으려고 쓴다.</summary>
        private static int[] _stamp;
        private static int _gen;

        private static int[] _queue;

        private static int _w, _h;
        private static Vector3 _min;

        private static bool _built;
        private static bool _tried;

        /// <summary>물을 흘린 중심 칸. 플레이어가 이 칸에 있는 동안은 다시 계산하지 않는다.</summary>
        private static int _centerX = int.MinValue;
        private static int _centerZ = int.MinValue;

        /// <summary>격자가 준비됐는가. 표시용.</summary>
        public static bool IsBuilt => _built;

        /// <summary>격자 칸 수. 표시용.</summary>
        public static int CellCount => _built ? _w * _h : 0;

        /// <summary>
        /// 다음에 쓸 때 격자를 새로 만들게 한다. <b>구역을 바꿀 때 반드시 부른다</b> —
        /// 안 부르면 새 구역에서 옛 건물 배치를 따라 걷는다.
        /// </summary>
        public static void Clear()
        {
            _built = false;
            _tried = false;
            _centerX = int.MinValue;
            _centerZ = int.MinValue;
        }

        //--------------------------------------------------------------------------
        // 격자 만들기
        //--------------------------------------------------------------------------
        /// <summary>
        /// 씬의 벽을 읽어 격자를 만든다. 구역마다 한 번만 돈다.
        ///
        /// 칸마다 주변을 검사하지 않고 <b>벽에서 거꾸로</b> 칸을 칠한다.
        /// 칸이 몇 만 개인데 칸마다 물리 검사를 돌리면 구역 진입이 눈에 띄게 멈춘다.
        /// 벽은 수백 개뿐이고 각 벽이 덮는 칸은 몇 개라, 이쪽이 수십 배 빠르다.
        /// </summary>
        private static void Build()
        {
            _built = false;
            _centerX = int.MinValue;
            _centerZ = int.MinValue;

            var wallLayer = LayerMask.NameToLayer("Wall");
            var allColliders = Object.FindObjectsByType<Collider>(FindObjectsSortMode.None);
            if (allColliders == null || allColliders.Length == 0)
                return;

            // 물리 엔진에 위치·크기를 먼저 밀어넣는다.
            //
            // 아래에서 <c>Collider.bounds</c> 와 <c>ClosestPoint</c> 로 벽을 읽는데,
            // 이 값들은 물리 엔진이 들고 있는 것이라 방금 옮기거나 만든 물체는
            // <b>아직 옛 크기로 남아 있다.</b> 구역이 막 올라온 프레임에 격자를 만들면
            // 건물을 엉뚱한 크기로 읽어 길이 통째로 틀린다.
            // 구역마다 한 번만 도는 코드라 여기서 한 번 맞춰두는 값이 싸다.
            Physics.SyncTransforms();

            // 벽 콜라이더(Wall 레이어)만 골라 모으면서 전체 범위를 잡는다.
            var cols = new List<Collider>(allColliders.Length);
            var has = false;
            var all = new Bounds();

            for (int i = 0; i < allColliders.Length; i++)
            {
                var col = allColliders[i];
                if (col == null || col.gameObject.layer != wallLayer)
                    continue;

                cols.Add(col);

                if (!has)
                {
                    all = col.bounds;
                    has = true;
                }
                else
                {
                    all.Encapsulate(col.bounds);
                }
            }

            if (!has)
                return;

            // 벽 밖의 빈 땅도 걸어야 하므로 여유를 둔다. Expand 는 전체 크기를 늘리므로
            // 사방으로 MARGIN 만큼 넓히려면 두 배를 넣는다.
            all.Expand(MARGIN * 2f);

            _min = all.min;
            _w = Mathf.CeilToInt(all.size.x / CELL) + 1;
            _h = Mathf.CeilToInt(all.size.z / CELL) + 1;

            if (_w < 2 || _h < 2 || _w * _h > MAX_CELLS)
            {
                Debug.LogWarning($"[FlowField] 격자 크기가 범위를 벗어나 길찾기를 끕니다 ({_w}x{_h}). " +
                                 "좀비는 직선으로 걷습니다.");
                return;
            }

            var count = _w * _h;
            if (_blocked == null || _blocked.Length < count)
            {
                _blocked = new bool[count];
                _dist = new int[count];
                _stamp = new int[count];
                _queue = new int[count];
            }
            else
            {
                System.Array.Clear(_blocked, 0, count);
            }

            _gen = 0;
            System.Array.Clear(_stamp, 0, count);

            //----------------------------------------------------------------------
            // 벽이 덮는 칸을 칠한다
            //----------------------------------------------------------------------
            for (int i = 0; i < cols.Count; i++)
            {
                var col = cols[i];
                var b = col.bounds;

                // 이 벽이 재는 높이에 걸치지 않으면(위층 벽 등) 1층 길을 막지 않는다.
                if (b.min.y > SAMPLE_HEIGHT + CLEARANCE || b.max.y < SAMPLE_HEIGHT - CLEARANCE)
                    continue;

                var x0 = Mathf.Max(0, CellX(b.min.x - CLEARANCE));
                var x1 = Mathf.Min(_w - 1, CellX(b.max.x + CLEARANCE));
                var z0 = Mathf.Max(0, CellZ(b.min.z - CLEARANCE));
                var z1 = Mathf.Min(_h - 1, CellZ(b.max.z + CLEARANCE));

                for (int z = z0; z <= z1; z++)
                for (int x = x0; x <= x1; x++)
                {
                    var idx = z * _w + x;
                    if (_blocked[idx])
                        continue;

                    var p = new Vector3(
                        _min.x + (x + 0.5f) * CELL,
                        SAMPLE_HEIGHT,
                        _min.z + (z + 0.5f) * CELL);

                    // 3차원 거리로 잰다. 평면 거리로 재면 위층 벽이 1층을 막는다.
                    var closest = col.ClosestPoint(p);
                    if ((closest - p).sqrMagnitude <= CLEARANCE * CLEARANCE)
                        _blocked[idx] = true;
                }
            }

            _built = true;
        }

        //--------------------------------------------------------------------------
        // 방향 묻기
        //--------------------------------------------------------------------------
        /// <summary>
        /// <paramref name="from"/> 에서 <paramref name="target"/> 으로 가려면 어느 쪽인가.
        ///
        /// 안내할 수 없으면 false 를 준다 — 격자 밖, 물이 안 닿은 자리, 벽 안 등.
        /// 그때는 부르는 쪽이 <b>직선으로</b> 가면 된다. 못 알려주는 것이
        /// 엉뚱하게 알려주는 것보다 낫다.
        /// </summary>
        public static bool TryGetDirection(Vector3 from, Vector3 target, out Vector3 direction)
        {
            direction = Vector3.zero;

            if (!_built)
            {
                // 한 번 실패했으면 매 프레임 다시 만들려 하지 않는다.
                // 벽이 없는 구역에서 좀비 30마리가 매 프레임 씬 전체를 뒤지게 된다.
                if (_tried)
                    return false;

                _tried = true;
                Build();

                if (!_built)
                    return false;
            }

            // 플레이어 칸에서 물을 흘린다.
            if (!TryCell(target, out var tx, out var tz))
                return false;

            // 플레이어가 벽에 붙어 서 있으면 그 칸이 막혀 있을 수 있다.
            // 그대로 포기하지 않고 옆의 뚫린 칸에서 흘린다.
            if (_blocked[tz * _w + tx] && !TryFindOpenNear(ref tx, ref tz))
                return false;

            if (tx != _centerX || tz != _centerZ)
            {
                Flood(tx, tz);
                _centerX = tx;
                _centerZ = tz;
            }

            if (!TryCell(from, out var fx, out var fz))
                return false;

            var here = fz * _w + fx;
            if (_stamp[here] != _gen)
                return false;   // 물이 안 닿았다 — 너무 멀거나 벽 안이다

            //----------------------------------------------------------------------
            // 주변 여덟 칸 중 플레이어에 더 가까운 칸으로 한 발
            //----------------------------------------------------------------------
            var best = _dist[here];
            var bestX = -1;
            var bestZ = -1;

            for (int dz = -1; dz <= 1; dz++)
            for (int dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dz == 0)
                    continue;

                var nx = fx + dx;
                var nz = fz + dz;
                if (nx < 0 || nx >= _w || nz < 0 || nz >= _h)
                    continue;

                var ni = nz * _w + nx;
                if (_stamp[ni] != _gen || _dist[ni] >= best)
                    continue;

                // 대각선은 모서리를 자르지 못하게 한다. 양옆이 다 뚫려 있어야 간다 —
                // 안 막으면 건물 모서리를 스치듯 통과해서 벽을 뚫고 지나간 것처럼 보인다.
                if (dx != 0 && dz != 0
                    && (_blocked[fz * _w + nx] || _blocked[nz * _w + fx]))
                    continue;

                best = _dist[ni];
                bestX = nx;
                bestZ = nz;
            }

            if (bestX < 0)
                return false;

            // 칸 방향(대각선 45도)이 아니라 <b>그 칸의 가운데</b>를 향한다.
            // 격자 방향만 쓰면 여덟 방향으로만 걸어서 각지게 보인다.
            var aim = new Vector3(
                _min.x + (bestX + 0.5f) * CELL,
                from.y,
                _min.z + (bestZ + 0.5f) * CELL);

            var d = aim - from;
            d.y = 0f;
            if (d.sqrMagnitude < 0.0001f)
                return false;

            direction = d.normalized;
            return true;
        }

        //--------------------------------------------------------------------------
        // 물 흘리기
        //--------------------------------------------------------------------------
        /// <summary>
        /// 중심 칸에서 사방으로 퍼뜨려 칸마다 걸음 수를 적는다.
        ///
        /// 배열을 매번 비우지 않는다. 대신 계산 번호(<see cref="_gen"/>)를 같이 적어서,
        /// 번호가 다른 칸은 "안 채워진 칸"으로 읽는다. 몇 만 칸을 초당 몇 번 비우는
        /// 것보다 이쪽이 싸다.
        /// </summary>
        private static void Flood(int cx, int cz)
        {
            _gen++;

            var head = 0;
            var tail = 0;

            var start = cz * _w + cx;
            _dist[start] = 0;
            _stamp[start] = _gen;
            _queue[tail++] = start;

            while (head < tail)
            {
                var cur = _queue[head++];
                var d = _dist[cur];
                if (d >= MAX_FLOOD)
                    continue;

                var x = cur % _w;
                var z = cur / _w;

                for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dz == 0)
                        continue;

                    var nx = x + dx;
                    var nz = z + dz;
                    if (nx < 0 || nx >= _w || nz < 0 || nz >= _h)
                        continue;

                    var ni = nz * _w + nx;
                    if (_blocked[ni] || _stamp[ni] == _gen)
                        continue;

                    // 대각선으로 모서리를 자르지 못하게 한다. 방향을 고를 때와 같은 규칙이라야
                    // "물은 지나갔는데 좀비는 못 가는" 자리가 안 생긴다.
                    if (dx != 0 && dz != 0
                        && (_blocked[z * _w + nx] || _blocked[nz * _w + x]))
                        continue;

                    _dist[ni] = d + 1;
                    _stamp[ni] = _gen;
                    _queue[tail++] = ni;
                }
            }
        }

        /// <summary>막힌 칸 주변에서 가장 가까운 뚫린 칸을 찾는다. 벽에 붙어 선 플레이어용.</summary>
        private static bool TryFindOpenNear(ref int cx, ref int cz)
        {
            const int MAX_RING = 3;

            for (int r = 1; r <= MAX_RING; r++)
            for (int dz = -r; dz <= r; dz++)
            for (int dx = -r; dx <= r; dx++)
            {
                // 테두리만 본다. 안쪽은 이미 지난 고리에서 봤다.
                if (Mathf.Abs(dx) != r && Mathf.Abs(dz) != r)
                    continue;

                var nx = cx + dx;
                var nz = cz + dz;
                if (nx < 0 || nx >= _w || nz < 0 || nz >= _h)
                    continue;

                if (_blocked[nz * _w + nx])
                    continue;

                cx = nx;
                cz = nz;
                return true;
            }

            return false;
        }

        //--------------------------------------------------------------------------
        // 좌표 <-> 칸
        //--------------------------------------------------------------------------
        private static int CellX(float worldX) => Mathf.FloorToInt((worldX - _min.x) / CELL);
        private static int CellZ(float worldZ) => Mathf.FloorToInt((worldZ - _min.z) / CELL);

        private static bool TryCell(Vector3 world, out int x, out int z)
        {
            x = CellX(world.x);
            z = CellZ(world.z);
            return x >= 0 && x < _w && z >= 0 && z < _h;
        }
    }
}
