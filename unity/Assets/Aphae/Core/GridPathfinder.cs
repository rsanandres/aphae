using System.Collections.Generic;
using UnityEngine;

namespace Aphae.Core
{
    /// <summary>Finds a route across the office floor.</summary>
    public interface IPathfinder
    {
        /// <summary>
        /// Waypoints from one point to another, ending at the reachable
        /// point nearest the goal, or null when there is no way through.
        /// </summary>
        List<Vector2> FindPath(Vector2 from, Vector2 to);

        /// <summary>Changes whenever routes may have changed.</summary>
        int Version { get; }
    }

    /// <summary>
    /// A* over the nav grid: eight directions, no cutting corners, then the
    /// cell path is pulled tight wherever there is a clear line.
    /// </summary>
    public sealed class GridPathfinder : IPathfinder
    {
        readonly NavGrid _grid;

        public GridPathfinder(NavGrid grid) => _grid = grid;

        public int Version => _grid.Version;

        static readonly Vector2Int[] Steps =
        {
            new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1),
            new Vector2Int(1, 1), new Vector2Int(1, -1), new Vector2Int(-1, 1), new Vector2Int(-1, -1),
        };
        const float Straight = 1f, Diagonal = 1.41421356f;

        public List<Vector2> FindPath(Vector2 from, Vector2 to)
        {
            Vector2Int start = _grid.NearestFree(from);
            Vector2Int goal = _grid.NearestFree(to);
            Vector2 goalPoint = _grid.IsWalkable(to) ? to : _grid.CentreOf(goal);
            if (!_grid.IsFree(start) || !_grid.IsFree(goal))
                return null;
            if (_grid.IsWalkable(from) && _grid.LineClear(from, goalPoint))
                return new List<Vector2> { goalPoint };

            int count = _grid.Columns * _grid.Rows;
            var cost = new float[count];
            var parent = new int[count];
            var closed = new bool[count];
            for (int i = 0; i < count; i++)
            {
                cost[i] = float.MaxValue;
                parent[i] = -1;
            }

            int startIndex = Index(start), goalIndex = Index(goal);
            var open = new Heap();
            cost[startIndex] = 0f;
            open.Push(startIndex, Estimate(start, goal));

            while (open.Count > 0)
            {
                int current = open.Pop();
                if (closed[current])
                    continue;
                if (current == goalIndex)
                    break;
                closed[current] = true;
                Vector2Int cell = Cell(current);

                foreach (var step in Steps)
                {
                    Vector2Int next = cell + step;
                    if (!_grid.IsFree(next))
                        continue;
                    // A diagonal step needs both of its sides open.
                    if (step.x != 0 && step.y != 0 &&
                        (!_grid.IsFree(new Vector2Int(cell.x + step.x, cell.y)) || !_grid.IsFree(new Vector2Int(cell.x, cell.y + step.y))))
                        continue;
                    int nextIndex = Index(next);
                    if (closed[nextIndex])
                        continue;
                    float nextCost = cost[current] + (step.x != 0 && step.y != 0 ? Diagonal : Straight);
                    if (nextCost >= cost[nextIndex])
                        continue;
                    cost[nextIndex] = nextCost;
                    parent[nextIndex] = current;
                    open.Push(nextIndex, nextCost + Estimate(next, goal));
                }
            }

            if (goalIndex != startIndex && parent[goalIndex] < 0)
                return null;

            var points = new List<Vector2>();
            for (int at = goalIndex; at >= 0; at = parent[at])
                points.Add(_grid.CentreOf(Cell(at)));
            points.Reverse();
            points[points.Count - 1] = goalPoint;
            return Smooth(_grid.IsWalkable(from) ? from : points[0], points);
        }

        /// <summary>Drop every waypoint that a clear straight line makes unnecessary.</summary>
        List<Vector2> Smooth(Vector2 from, List<Vector2> points)
        {
            var result = new List<Vector2>();
            Vector2 anchor = from;
            int i = 0;
            while (i < points.Count)
            {
                int furthest = i;
                for (int j = points.Count - 1; j > i; j--)
                {
                    if (_grid.LineClear(anchor, points[j]))
                    {
                        furthest = j;
                        break;
                    }
                }
                result.Add(points[furthest]);
                anchor = points[furthest];
                i = furthest + 1;
            }
            return result;
        }

        int Index(Vector2Int cell) => cell.y * _grid.Columns + cell.x;
        Vector2Int Cell(int index) => new Vector2Int(index % _grid.Columns, index / _grid.Columns);

        // Octile distance: exact for eight-direction movement on an open grid.
        static float Estimate(Vector2Int a, Vector2Int b)
        {
            int dx = Mathf.Abs(a.x - b.x), dy = Mathf.Abs(a.y - b.y);
            return Straight * Mathf.Max(dx, dy) + (Diagonal - Straight) * Mathf.Min(dx, dy);
        }

        /// <summary>A small binary min-heap of (cell, priority).</summary>
        internal sealed class Heap
        {
            readonly List<(int item, float priority)> _items = new List<(int, float)>();
            public int Count => _items.Count;

            public void Push(int item, float priority)
            {
                _items.Add((item, priority));
                int i = _items.Count - 1;
                while (i > 0)
                {
                    int up = (i - 1) / 2;
                    if (_items[up].priority <= _items[i].priority)
                        break;
                    (_items[up], _items[i]) = (_items[i], _items[up]);
                    i = up;
                }
            }

            public int Pop()
            {
                int top = _items[0].item;
                int last = _items.Count - 1;
                _items[0] = _items[last];
                _items.RemoveAt(last);
                int i = 0;
                while (true)
                {
                    int left = i * 2 + 1, right = left + 1, smallest = i;
                    if (left < _items.Count && _items[left].priority < _items[smallest].priority) smallest = left;
                    if (right < _items.Count && _items[right].priority < _items[smallest].priority) smallest = right;
                    if (smallest == i)
                        break;
                    (_items[smallest], _items[i]) = (_items[i], _items[smallest]);
                    i = smallest;
                }
                return top;
            }
        }
    }
}
