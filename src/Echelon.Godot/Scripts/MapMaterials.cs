using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Echelon.Core.Map;
using Echelon.Core.Sim;
using Echelon.Core.Zoom;
using Godot;

namespace Echelon.GodotClient;

/// <summary>
/// Owns the shared map shaders and the textures they read: a baked per-32m data map of the theater
/// (height, river distance, urban, forest) and runtime-generated tiling noise. No image files involved.
/// </summary>
public sealed class MapMaterials
{
    public static readonly Color BackdropColor = new(0.07f, 0.10f, 0.14f);

    private readonly List<ShaderMaterial> _zoomAware = new();
    private readonly Image _controlImage;
    private readonly ImageTexture _controlTexture;
    private int _uploadedControlVersion = -1;

    public ShaderMaterial Terrain { get; }
    public ShaderMaterial Water { get; }
    public ShaderMaterial Road { get; }

    public MapMaterials(TheaterMap map)
    {
        var (noise, detailNormal) = BuildNoiseTextures();
        _controlImage = Image.CreateEmpty(TerritoryControlGrid.Columns, TerritoryControlGrid.Rows, false, Image.Format.Rf);
        _controlTexture = ImageTexture.CreateFromImage(_controlImage);

        Terrain = Create("terrain");
        Terrain.SetShaderParameter("field_tex", BuildFieldTexture(map));
        Terrain.SetShaderParameter("control_tex", _controlTexture);
        Terrain.SetShaderParameter("noise_tex", noise);
        Terrain.SetShaderParameter("detail_normal_tex", detailNormal);
        Terrain.SetShaderParameter("field_texels", new Vector2(TerrainHeightfield.Columns + 1, TerrainHeightfield.Rows + 1));
        Terrain.SetShaderParameter("field_cell", (float)TerrainHeightfield.CellSizeMeters);
        Terrain.SetShaderParameter("theater_size", new Vector2((float)TheaterMap.TheaterWidthMeters, (float)TheaterMap.TheaterDepthMeters));
        var nations = TheaterMap.NationBounds;
        Terrain.SetShaderParameter("nation_rect", new Vector4((float)nations.MinX, (float)nations.MinZ, (float)nations.MaxX, (float)nations.MaxZ));
        Terrain.SetShaderParameter("river_half_width", (float)TheaterMap.RiverHalfWidthMeters);
        Terrain.SetShaderParameter("street_river_clearance", (float)TheaterMap.RiverHalfWidthMeters + 28f);
        Terrain.SetShaderParameter("block_size", (float)TheaterGenerator.CityBlockMeters);
        Terrain.SetShaderParameter("street_half_width", (float)TheaterGenerator.CityStreetWidthMeters * 0.5f);
        Terrain.SetShaderParameter("backdrop_color", BackdropColor);

        Water = Create("water");
        Water.SetShaderParameter("noise_tex", noise);
        Water.SetShaderParameter("detail_normal_tex", detailNormal);
        Water.SetShaderParameter("river_half_width", (float)TheaterMap.RiverHalfWidthMeters);

        Road = Create("road");
        Road.SetShaderParameter("noise_tex", noise);
        Road.SetShaderParameter("block_size", (float)TheaterGenerator.CityBlockMeters);
    }

    /// <param name="priority">Draw order among overlapping lines (higher draws on top).</param>
    public ShaderMaterial CreateAtlasLine(Color color, float trueHalfWidth, float minHalfPixels, int priority, float dashPixels = 0f)
    {
        var mat = Create("atlas_line");
        mat.RenderPriority = priority;
        mat.SetShaderParameter("line_color", color);
        mat.SetShaderParameter("true_half_width", trueHalfWidth);
        mat.SetShaderParameter("min_half_pixels", minHalfPixels);
        mat.SetShaderParameter("dash_pixels", dashPixels);
        return mat;
    }

    public void Sync(ZoomController zoom, float metersPerPixel, TerritoryControlGrid? territory = null)
    {
        foreach (var mat in _zoomAware)
            mat.SetShaderParameter("meters_per_pixel", metersPerPixel);

        float atlas = Mathf.SmoothStep(1_700f, 6_500f, (float)zoom.ViewWidthMeters);
        Terrain.SetShaderParameter("atlas_blend", atlas);
        Terrain.SetShaderParameter("footprint_blend", zoom.StreamMicroChunks ? 0f : 1f);
        Water.SetShaderParameter("flow_speed", zoom.AnimationsEnabled ? 1f : 0f);

        if (territory != null && territory.Version != _uploadedControlVersion)
        {
            var bytes = MemoryMarshal.AsBytes(territory.RawValues).ToArray();
            _controlImage.SetData(TerritoryControlGrid.Columns, TerritoryControlGrid.Rows, false, Image.Format.Rf, bytes);
            _controlTexture.Update(_controlImage);
            _uploadedControlVersion = territory.Version;
        }
    }

    private ShaderMaterial Create(string shaderName)
    {
        var mat = new ShaderMaterial { Shader = ResourceLoader.Load<Shader>($"res://Shaders/{shaderName}.gdshader") };
        _zoomAware.Add(mat);
        return mat;
    }

    private static ImageTexture BuildFieldTexture(TheaterMap map)
    {
        int width = TerrainHeightfield.Columns + 1;
        int height = TerrainHeightfield.Rows + 1;
        var texels = new float[width * height * 4];
        var ground = map.Heightfield;

        Parallel.For(0, height, iz =>
        {
            for (int ix = 0; ix < width; ix++)
            {
                var pos = TerrainHeightfield.VertexPosition(ix, iz);
                int o = (iz * width + ix) * 4;
                texels[o] = ground.VertexElevation(ix, iz) * TerrainAtlasRenderer.ElevationVisualScale;
                texels[o + 1] = (float)map.GetRiverSignedDistance(pos);
                texels[o + 2] = (float)map.GetUrbanDensity(pos);
                texels[o + 3] = (float)map.GetForestDensity(pos);
            }
        });

        var bytes = MemoryMarshal.AsBytes(texels.AsSpan()).ToArray();
        return ImageTexture.CreateFromImage(Image.CreateFromData(width, height, false, Image.Format.Rgbaf, bytes));
    }

    private static (ImageTexture Noise, ImageTexture DetailNormal) BuildNoiseTextures()
    {
        const int size = 512;
        byte[] broad = SeamlessNoise(size, 101, FastNoiseLite.NoiseTypeEnum.SimplexSmooth, 0.010f, 5);
        byte[] fine = SeamlessNoise(size, 202, FastNoiseLite.NoiseTypeEnum.SimplexSmooth, 0.045f, 4);
        byte[] cells = SeamlessNoise(size, 303, FastNoiseLite.NoiseTypeEnum.Cellular, 0.060f, 2);

        var packed = new byte[size * size * 3];
        var normals = new byte[size * size * 3];
        float Height(int x, int y)
        {
            int i = ((y + size) % size) * size + (x + size) % size;
            return (broad[i] * 0.55f + fine[i] * 0.45f) / 255f;
        }

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                int i = y * size + x;
                packed[i * 3] = broad[i];
                packed[i * 3 + 1] = fine[i];
                packed[i * 3 + 2] = cells[i];

                var n = new Vector3((Height(x - 1, y) - Height(x + 1, y)) * 9f, (Height(x, y - 1) - Height(x, y + 1)) * 9f, 1f).Normalized();
                normals[i * 3] = (byte)Math.Clamp((n.X * 0.5f + 0.5f) * 255f, 0f, 255f);
                normals[i * 3 + 1] = (byte)Math.Clamp((n.Y * 0.5f + 0.5f) * 255f, 0f, 255f);
                normals[i * 3 + 2] = (byte)Math.Clamp((n.Z * 0.5f + 0.5f) * 255f, 0f, 255f);
            }
        }
        return (ToMipmappedTexture(size, packed), ToMipmappedTexture(size, normals));
    }

    private static byte[] SeamlessNoise(int size, int seed, FastNoiseLite.NoiseTypeEnum type, float frequency, int octaves)
    {
        using var noise = new FastNoiseLite
        {
            Seed = seed,
            NoiseType = type,
            Frequency = frequency,
            FractalType = FastNoiseLite.FractalTypeEnum.Fbm,
            FractalOctaves = octaves
        };
        using var img = noise.GetSeamlessImage(size, size);
        img.Convert(Image.Format.L8);
        return img.GetData();
    }

    private static ImageTexture ToMipmappedTexture(int size, byte[] rgb)
    {
        var img = Image.CreateFromData(size, size, false, Image.Format.Rgb8, rgb);
        img.GenerateMipmaps();
        return ImageTexture.CreateFromImage(img);
    }
}
