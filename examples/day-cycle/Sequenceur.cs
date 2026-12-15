/// <summary>Une journée complète : 144 images, une toutes les 10 minutes (00:00 -> 23:50).</summary>
public class Sequenceur : Sequencer
{
    bool built;
    Water? lake;

    static float Hills(float x, float z)
    {
        float d = MathF.Sqrt(x * x + z * z);
        float h = 1.6f * MathF.Sin(x * 0.09f + 0.6f) * MathF.Cos(z * 0.075f) + 0.7f * MathF.Sin(x * 0.23f + z * 0.17f);
        float t = Math.Clamp((d - 38f) / 30f, 0f, 1f);
        h += t * t * (3f - 2f * t) * (16f + 7f * MathF.Sin(x * 0.045f + 1.3f) + 5f * MathF.Cos(z * 0.06f));
        // le lac
        float lx = x - 4f, lz = z + 8f;
        h -= 4.2f * MathF.Exp(-(lx * lx + lz * lz) / 170f);
        return h + 1.2f;
    }

    void Build()
    {
        built = true;
        var scene = Game.Scene;

        // Soleil + ciel physique + nuages volumétriques
        scene.Sun = new Sun { TimeOfDay = 12f, Latitude = 38f, Declination = 14f, NorthRotation = 0f, AtmosphericLighting = true };
        scene.Skybox = new Skybox(new PhysicalSky
        {
            MieCoefficient = 0.026f, Stars = true, ImageBasedLighting = true,
            Clouds = new CloudLayer { Coverage = 0.5f, Density = 1f, CloudType = 0.7f, Seed = 7, WindSpeed = 6f, Evolution = 0.3f }
        });
        scene.Fog = 0.0016f;

        // Sol : collines, plaine, montagnes lointaines
        var ground = new GameObject(Primitives.Heightmap(220f, 220f, 330, Hills, (x, z, h) =>
        {
            float g = Math.Clamp((h - 0.3f) / 5f, 0f, 1f);
            var sand = new Vector4(0.62f, 0.55f, 0.40f, 1f);
            var grass = new Vector4(0.20f, 0.36f, 0.14f, 1f);
            var rock = new Vector4(0.34f, 0.32f, 0.31f, 1f);
            var snow = new Vector4(0.92f, 0.94f, 0.98f, 1f);
            Vector4 c = h < 0.5f ? sand : Vector4.Lerp(grass, rock, Math.Clamp((h - 4f) / 7f, 0f, 1f));
            if (h > 0.5f && h < 1.4f) c = Vector4.Lerp(sand, grass, (h - 0.5f) / 0.9f);
            if (h > 15f) c = Vector4.Lerp(c, snow, Math.Clamp((h - 15f) / 4f, 0f, 1f));
            return c;
        }), 0, 0, 0) { Name = "Ground" };
        ground.Material.Roughness = 0.95f; ground.Material.Metallic = 0f;
        scene.Add(ground);

        lake = new Water(x: 4f, level: -0.6f, z: -8f, width: 34f, depth: 34f)
        { Name = "Lake", WaveHeight = 0.06f, WaveLength = 3.5f, Speed = 0.6f, ReachHorizon = false };
        scene.Add(lake);

        scene.Grass = new GrassLayer { Height = 0.5f, WindStrength = 0.4f, MaxDistance = 45f };
        scene.Grass.Scatter(new Vector2(-30, -22), new Vector2(34, 30), 38f, (x, z) =>
        {
            float h = Hills(x, z);
            return h > 1.5f && h < 5f ? h : null;
        });

        // Objets PBR : métal, verre mat, pierre, émissif
        GameObject Obj(Mesh m, float x, float z, float lift, Color4 c, float metal, float rough, string name, float sy = 1f)
        {
            var o = new GameObject(m, x, Hills(x, z) + lift, z) { Name = name, Color = c };
            o.Material.Metallic = metal; o.Material.Roughness = rough; scene.Add(o); return o;
        }
        Obj(Primitives.Sphere(0.9f), -3.5f, 6f, 0.9f, new Color4(0.95f, 0.8f, 0.55f, 1f), 1f, 0.08f, "Or");
        Obj(Primitives.Sphere(0.9f), -1.0f, 8.5f, 0.9f, new Color4(0.85f, 0.88f, 0.92f, 1f), 1f, 0.02f, "Miroir");
        Obj(Primitives.Sphere(0.9f), 1.8f, 5.5f, 0.9f, new Color4(0.75f, 0.12f, 0.1f, 1f), 0f, 0.25f, "Laque");
        Obj(Primitives.Cube(1.6f), -7f, 3f, 0.8f, new Color4(0.55f, 0.55f, 0.58f, 1f), 0f, 0.9f, "Pierre");
        var monolith = Obj(Primitives.Cube(1f), 9f, 4f, 2.2f, new Color4(0.06f, 0.06f, 0.07f, 1f), 0.6f, 0.15f, "Monolithe");
        monolith.Scale = new Vector3(1.2f, 4.4f, 0.6f);
        var lamp = Obj(Primitives.Sphere(0.25f), 5.2f, 5.2f, 1.2f, Color4.White, 0f, 0.5f, "Lampe");
        lamp.Material.Emissive = new Color4(1f, 0.75f, 0.45f, 1f); lamp.Material.EmissiveIntensity = 6f;
        scene.AddLight(new PointLight(lamp.Position + new Vector3(0, 0.2f, 0), new Color4(1f, 0.72f, 0.4f, 1f), 14f, 14f));
        for (int i = 0; i < 9; i++)
        {
            float a = i * 0.7f; float r = 5f + (i % 3) * 3f;
            Obj(Primitives.Cone(0.8f, 3.2f), -13f + MathF.Cos(a) * r, -4f + MathF.Sin(a) * r, 1.6f, new Color4(0.10f, 0.26f, 0.12f, 1f), 0f, 0.9f, "Pin" + i);
        }
    }

    public override void Animate(float t)
    {
        if (!built) Build();
        var scene = Game.Scene;
        float hour = Environment.GetEnvironmentVariable("SOL_HOUR") is { } s ? float.Parse(s, System.Globalization.CultureInfo.InvariantCulture)
                                                                              : 24f * t / Duration;
        scene.Sun!.TimeOfDay = hour;
        // lampe : allumée la nuit
        float night = hour < 5.5f || hour > 19.5f ? 1f : (hour < 7f ? 1f - (hour - 5.5f) / 1.5f : (hour > 18f ? (hour - 18f) / 1.5f : 0f));
        Game.Find("Lampe")!.Material.EmissiveIntensity = 0.3f + 7f * night;
        Shoot(new Vector3(-13f, 3.4f, 17f), new Vector3(5f, 3.2f, -12f), fov: 62f);
    }
}
