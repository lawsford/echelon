using Echelon.Core.World;

namespace Echelon.Core.Map;

/// <summary>
/// Viewport-driven spatial chunk streamer for Levels D and E.
/// Streams only visible 256m chunks (+1 margin) and evicts everything cleanly above Level D.
/// </summary>
public sealed class ChunkStreamer
{
    private readonly TheaterMap _map;
    private readonly Dictionary<ChunkCoord, ChunkData> _loaded = new();
    private readonly HashSet<ChunkCoord> _desiredScratch = new();
    private readonly List<ChunkCoord> _evictScratch = new();

    public int MaxActiveChunks { get; }
    public IReadOnlyDictionary<ChunkCoord, ChunkData> LoadedChunks => _loaded;
    public int LoadedCount => _loaded.Count;

    public ChunkStreamer(TheaterMap map, int maxActiveChunks = 196)
    {
        _map = map;
        MaxActiveChunks = maxActiveChunks;
    }

    /// <summary>
    /// Synchronizes loaded chunks against the current camera bounds.
    /// Returns true if the active chunk set changed (so GPU MultiMeshes know when to rebuild).
    /// </summary>
    public bool Update(WorldBounds visibleBounds, bool streamingEnabled)
    {
        if (!streamingEnabled)
        {
            if (_loaded.Count == 0) return false;
            _loaded.Clear();
            return true;
        }

        var expanded = visibleBounds.Expand(TheaterMap.ChunkSizeMeters);
        var minC = ChunkCoord.FromWorldPos(new(expanded.MinX, expanded.MinZ), TheaterMap.ChunkSizeMeters);
        var maxC = ChunkCoord.FromWorldPos(new(expanded.MaxX, expanded.MaxZ), TheaterMap.ChunkSizeMeters);

        _desiredScratch.Clear();
        for (int cx = minC.X; cx <= maxC.X; cx++)
        {
            for (int cz = minC.Z; cz <= maxC.Z; cz++)
            {
                if (_desiredScratch.Count >= MaxActiveChunks) break;
                var coord = new ChunkCoord(cx, cz);
                if (_map.Bounds.Intersects(coord.ToWorldBounds(TheaterMap.ChunkSizeMeters)))
                    _desiredScratch.Add(coord);
            }
        }

        bool changed = false;

        _evictScratch.Clear();
        foreach (var existing in _loaded.Keys)
        {
            if (!_desiredScratch.Contains(existing))
                _evictScratch.Add(existing);
        }
        foreach (var key in _evictScratch)
        {
            _loaded.Remove(key);
            changed = true;
        }

        foreach (var coord in _desiredScratch)
        {
            if (!_loaded.ContainsKey(coord))
            {
                _loaded[coord] = TheaterGenerator.GenerateChunk(_map, coord);
                changed = true;
            }
        }

        return changed;
    }
}
