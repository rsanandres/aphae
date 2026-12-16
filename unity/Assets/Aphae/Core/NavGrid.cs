using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aphae.Core
{
    /// <summary>
    /// The walkable floor as a grid of small cells. A cell is blocked when
    /// its centre lies inside a piece of furniture grown by the agent's
    /// radius, so a path along free cells never clips a desk.
    /// </summary>
    public sealed class NavGrid
    {
        public const float CellSize = 4f;

        readonly Rect _bounds;
        readonly bool[] _blocked;

        public int Columns { get; }
        public int Rows { get; }
        /// <summary>Goes up every time the grid is rebuilt, so walkers know to re-path.</summary>
        public int Version { get; private set; }

        public NavGrid(Rect floor)
        {
            _bounds = floor;
            Columns = Mathf.CeilToInt(floor.width / CellSize);
            Rows = Mathf.CeilToInt(floor.height / CellSize);
            _blocked = new bool[Columns * Rows];
        }

        /// <summary>Block the cells under each rectangle, grown by the agent radius.</summary>
        public void Rebuild(IEnumerable<Rect> obstacles) => Rebuild(obstacles, null);

        /// <summary>
        /// Block a pre-authored mask (one flag per cell, row-major) and then
        /// each rectangle, grown by the agent radius. A null mask is the
        /// office: only the rectangles count.
        /// </summary>
        public void Rebuild(IEnumerable<Rect> obstacles, bool[] staticBlocked)
        {
            Array.Clear(_blocked, 0, _blocked.Length);
            if (staticBlocked != null && staticBlocked.Length == _blocked.Length)
                Array.Copy(staticBlocked, _blocked, _blocked.Length);
            foreach (Rect obstacle in obstacles)
            {
                float r = Config.AgentRadius;
                Rect grown = new Rect(obstacle.xMin - r, obstacle.yMin - r, obstacle.width + r * 2f, obstacle.height + r * 2f);
                Vector2Int from = CellOf(new Vector2(grown.xMin, grown.yMin));
                Vector2Int to = CellOf(new Vector2(grown.xMax, grown.yMax));
                for (int y = from.y; y <= to.y; y++)
                {
                    for (int x = from.x; x <= to.x; x++)
                    {
                        Vector2 centre = CentreOf(new Vector2Int(x, y));
                        if (centre.x >= grown.xMin && centre.x <= grown.xMax && centre.y >= grown.yMin && centre.y <= grown.yMax)
                            _blocked[y * Columns + x] = true;
                    }
                }
            }
            Version++;
        }

        /// <summary>After a load: the floor under the furniture where it now is, with the number it was saved with. Nobody has to look for another way.</summary>
        internal void RebuildAsLoaded(IEnumerable<Rect> obstacles, bool[] staticBlocked)
        {
            int version = Version;
            Rebuild(obstacles, staticBlocked);
            Version = version;
        }

        /// <summary>The same floor as another grid of this size, with these cells taken as well.</summary>
        internal void CopyFrom(NavGrid other, Func<Vector2, bool> taken)
        {
            for (int i = 0; i < _blocked.Length; i++)
                _blocked[i] = other._blocked[i] || taken(CentreOf(new Vector2Int(i % Columns, i / Columns)));
            Version++;
        }

        public bool InGrid(Vector2Int cell) => cell.x >= 0 && cell.y >= 0 && cell.x < Columns && cell.y < Rows;

        public bool IsFree(Vector2Int cell) => InGrid(cell) && !_blocked[cell.y * Columns + cell.x];

        /// <summary>The cell a point falls in, clamped onto the floor.</summary>
        public Vector2Int CellOf(Vector2 point)
        {
            return new Vector2Int(
                Mathf.Clamp(Mathf.FloorToInt((point.x - _bounds.xMin) / CellSize), 0, Columns - 1),
                Mathf.Clamp(Mathf.FloorToInt((point.y - _bounds.yMin) / CellSize), 0, Rows - 1));
        }

        public Vector2 CentreOf(Vector2Int cell)
        {
            return new Vector2(_bounds.xMin + (cell.x + 0.5f) * CellSize, _bounds.yMin + (cell.y + 0.5f) * CellSize);
        }

        public bool IsWalkable(Vector2 point) => _bounds.Contains(point) && IsFree(CellOf(point));

        /// <summary>The closest free cell to a point (the point's own cell if it is free).</summary>
        public Vector2Int NearestFree(Vector2 point)
        {
            Vector2Int start = CellOf(point);
            if (IsFree(start))
                return start;
            Vector2Int best = start;
            float bestDistance = float.MaxValue;
            for (int radius = 1; radius < Mathf.Max(Columns, Rows); radius++)
            {
                for (int y = start.y - radius; y <= start.y + radius; y++)
                {
                    for (int x = start.x - radius; x <= start.x + radius; x++)
                    {
                        if (Mathf.Max(Mathf.Abs(x - start.x), Mathf.Abs(y - start.y)) != radius)
                            continue; // only the ring at this radius
                        var cell = new Vector2Int(x, y);
                        if (!IsFree(cell))
                            continue;
                        float distance = (CentreOf(cell) - point).sqrMagnitude;
                        if (distance < bestDistance)
                        {
                            bestDistance = distance;
                            best = cell;
                        }
                    }
                }
                // One more ring could still hold a nearer cell on the diagonal; none beyond that.
                if (bestDistance < float.MaxValue && radius * CellSize > Mathf.Sqrt(bestDistance))
                    break;
            }
            return best;
        }

        /// <summary>
        /// True when the straight line between two points stays on free
        /// cells. Walks every cell the line passes through, so it cannot
        /// skip over the corner of a blocked one.
        /// </summary>
        public bool LineClear(Vector2 from, Vector2 to)
        {
            float x0 = (from.x - _bounds.xMin) / CellSize, y0 = (from.y - _bounds.yMin) / CellSize;
            float x1 = (to.x - _bounds.xMin) / CellSize, y1 = (to.y - _bounds.yMin) / CellSize;
            Vector2Int cell = CellOf(from), end = CellOf(to);
            float dx = x1 - x0, dy = y1 - y0;
            int stepX = dx > 0f ? 1 : dx < 0f ? -1 : 0, stepY = dy > 0f ? 1 : dy < 0f ? -1 : 0;
            float nextX = stepX != 0 ? ((stepX > 0 ? cell.x + 1 : cell.x) - x0) / dx : float.MaxValue;
            float nextY = stepY != 0 ? ((stepY > 0 ? cell.y + 1 : cell.y) - y0) / dy : float.MaxValue;
            float deltaX = stepX != 0 ? stepX / dx : float.MaxValue;
            float deltaY = stepY != 0 ? stepY / dy : float.MaxValue;

            for (int guard = Columns + Rows + 4; guard > 0; guard--)
            {
                if (!IsFree(cell))
                    return false;
                if (cell == end)
                    return true;
                // The segment ends before it reaches another cell edge (or exactly on one, where
                // the cell the end point is counted in need not be the one a step would land on).
                if (Mathf.Min(nextX, nextY) >= 1f - 1e-5f)
                    return IsFree(end);
                if (Mathf.Abs(nextX - nextY) < 1e-5f)
                {
                    // Exactly through a corner: both cells beside it must be open.
                    if (!IsFree(new Vector2Int(cell.x + stepX, cell.y)) || !IsFree(new Vector2Int(cell.x, cell.y + stepY)))
                        return false;
                    cell.x += stepX;
                    cell.y += stepY;
                    nextX += deltaX;
                    nextY += deltaY;
                }
                else if (nextX < nextY)
                {
                    cell.x += stepX;
                    nextX += deltaX;
                }
                else
                {
                    cell.y += stepY;
                    nextY += deltaY;
                }
            }
            return IsFree(end);
        }

        /// <summary>All free cells connected to a starting cell.</summary>
        public HashSet<Vector2Int> Region(Vector2Int start)
        {
            var region = new HashSet<Vector2Int>();
            if (!IsFree(start))
                return region;
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(start);
            region.Add(start);
            while (queue.Count > 0)
            {
                Vector2Int cell = queue.Dequeue();
                foreach (var step in Steps4)
                {
                    Vector2Int next = cell + step;
                    if (IsFree(next) && region.Add(next))
                        queue.Enqueue(next);
                }
            }
            return region;
        }

        static readonly Vector2Int[] Steps4 = { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };
    }
}
