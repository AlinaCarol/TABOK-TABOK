using Godot;
using System;
using System.Collections.Generic;

namespace CrossyRoadBase;

public enum CrowdKind { Shopper, Student, Churchgoer, Traveler, Tourist }

/// <summary>What the inside of one landmark looks like and who walks around in it.</summary>
public sealed class InteriorTheme
{
    public string Title;
    public CrowdKind Crowd;
    public Color FloorA, FloorB, Wall, Accent;
}

/// <summary>
/// A glowing gold tile in front of every landmark: hop onto it and press E to go inside.
/// </summary>
public partial class DoorMarker : Node3D
{
    StandardMaterial3D mat;
    float time;

    public override void _Ready()
    {
        AddChild(Util.Glow(new Vector3(0.9f, 0.04f, 0.9f), new Color("#ffd54f"), new Vector3(0, 0.06f, 0), 1f, out mat, 2f));
        AddChild(new Label3D
        {
            Text = "ENTER",
            FontSize = 40,
            PixelSize = 0.008f,
            OutlineSize = 10,
            Modulate = new Color("#ffd54f"),
            OutlineModulate = Colors.Black,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
            Position = new Vector3(0, 1.3f, 0)
        });
    }

    public override void _Process(double delta)
    {
        time += (float)delta;
        if (mat != null) mat.EmissionEnergyMultiplier = 1.5f + 2f * (0.5f + 0.5f * Mathf.Sin(time * 4f));
    }
}

/// <summary>A shopper, student, churchgoer, traveler or tourist who strolls back and forth along one corridor row.</summary>
public partial class CrowdMember : Node3D
{
    public float Speed;
    public float HalfLen = 0.32f;
    public int RowIndex;
    public string KindName = "person";

    const float WalkLimit = 7.6f;      // they turn up at one wall and vanish into a shop doorway at the other
    const float VisibleLimit = 7.0f;
    static readonly Random Rng = new();

    Node3D model, legL, legR, armL, armR;
    float time, phase, sayTimer;
    string[] lines;

    public void Init(CrowdKind kind, float speed, int row, string[] dialogue)
    {
        Speed = speed;
        RowIndex = row;
        lines = dialogue;
        phase = (float)Rng.NextDouble() * 6.28f;
        sayTimer = 1.5f + (float)Rng.NextDouble() * 6f;
        KindName = kind switch
        {
            CrowdKind.Shopper => "shopper",
            CrowdKind.Student => "student",
            CrowdKind.Churchgoer => "churchgoer",
            CrowdKind.Traveler => "traveler",
            _ => "tourist"
        };
        Build(kind);
        model.Rotation = new Vector3(0, speed > 0 ? -Mathf.Pi / 2 : Mathf.Pi / 2, 0);
    }

    static Node3D Limb(Node3D root, Vector3 pivotPos, Vector3 size, Color c)
    {
        var pivot = new Node3D { Position = pivotPos };
        pivot.AddChild(Util.Box(size, c, new Vector3(0, -size.Y / 2, 0)));
        root.AddChild(pivot);
        return pivot;
    }

    static T Pick<T>(T[] items) => items[Rng.Next(items.Length)];

    void Build(CrowdKind kind)
    {
        Color[] skins = { new("#f1c27d"), new("#c68642"), new("#8d5524"), new("#e0ac69") };
        Color[] hairs = { new("#2b1d14"), new("#1a1415"), new("#3b2a20") };
        Color[] bright = { new("#e74c3c"), new("#3498db"), new("#f1c40f"), new("#9b59b6"), new("#1abc9c"), new("#e67e22"), new("#ec407a") };
        Color skin = Pick(skins), hair = Pick(hairs);
        bool girl = Rng.Next(2) == 0;

        Color shirt = Pick(bright), pants = new("#2c3e50");
        switch (kind)
        {
            case CrowdKind.Student: shirt = new("#f6f6f6"); pants = girl ? skin : new Color("#222228"); break;
            case CrowdKind.Churchgoer: shirt = girl ? new Color("#f5f5f5") : new Color("#f1e3c8"); pants = new Color("#1d1d21"); break;
            case CrowdKind.Traveler: pants = new Color("#5d4037"); break;
        }

        model = new Node3D();
        AddChild(model);

        legL = Limb(model, new Vector3(-0.1f, 0.35f, 0), new Vector3(0.17f, 0.35f, 0.2f), pants);
        legR = Limb(model, new Vector3(0.1f, 0.35f, 0), new Vector3(0.17f, 0.35f, 0.2f), pants);
        model.AddChild(Util.Box(new Vector3(0.45f, 0.4f, 0.28f), shirt, new Vector3(0, 0.55f, 0)));
        armL = Limb(model, new Vector3(-0.28f, 0.72f, 0), new Vector3(0.12f, 0.34f, 0.12f), skin);
        armR = Limb(model, new Vector3(0.28f, 0.72f, 0), new Vector3(0.12f, 0.34f, 0.12f), skin);
        model.AddChild(Util.Box(new Vector3(0.3f, 0.3f, 0.3f), skin, new Vector3(0, 0.9f, 0)));
        model.AddChild(Util.Box(new Vector3(0.32f, 0.1f, 0.32f), hair, new Vector3(0, 1.07f, 0)));
        model.AddChild(Util.Box(new Vector3(0.06f, 0.06f, 0.04f), Colors.Black, new Vector3(-0.07f, 0.93f, -0.15f)));
        model.AddChild(Util.Box(new Vector3(0.06f, 0.06f, 0.04f), Colors.Black, new Vector3(0.07f, 0.93f, -0.15f)));

        switch (kind)
        {
            case CrowdKind.Shopper:      // shopping bags swinging from the hand
                armR.AddChild(Util.Box(new Vector3(0.2f, 0.24f, 0.1f), Pick(bright), new Vector3(0.0f, -0.4f, 0f)));
                armL.AddChild(Util.Box(new Vector3(0.18f, 0.2f, 0.1f), Pick(bright), new Vector3(0.0f, -0.38f, 0f)));
                break;

            case CrowdKind.Student:      // plaid skirt for the girls, green USC lanyard, backpack
                if (girl) model.AddChild(Util.Box(new Vector3(0.46f, 0.2f, 0.32f), new Color("#868f52"), new Vector3(0, 0.4f, 0)));
                model.AddChild(Util.Box(new Vector3(0.05f, 0.26f, 0.02f), new Color("#1b6b3a"), new Vector3(0, 0.6f, -0.15f)));
                model.AddChild(Util.Box(new Vector3(0.09f, 0.12f, 0.02f), new Color("#1b6b3a"), new Vector3(0, 0.45f, -0.16f)));
                model.AddChild(Util.Box(new Vector3(0.32f, 0.36f, 0.14f), Pick(new[] { new Color("#263238"), new Color("#1b5e20"), new Color("#37474f") }), new Vector3(0, 0.58f, 0.21f)));
                break;

            case CrowdKind.Churchgoer:   // a lace veil or a hat, clasped hands
                model.AddChild(Util.Box(new Vector3(0.36f, 0.14f, 0.36f), girl ? new Color("#f5f5f5") : new Color("#3e2723"), new Vector3(0, 1.17f, 0)));
                break;

            case CrowdKind.Traveler:     // a rolling suitcase
                model.AddChild(Util.Box(new Vector3(0.34f, 0.46f, 0.2f), Pick(bright), new Vector3(0.45f, 0.25f, 0)));
                model.AddChild(Util.Box(new Vector3(0.03f, 0.3f, 0.03f), new Color("#424242"), new Vector3(0.45f, 0.62f, 0)));
                break;

            default:                     // tourist: sun hat and a camera
                model.AddChild(Util.Cyl(0.3f, 0.3f, 0.04f, new Color("#e8d28a"), new Vector3(0, 1.14f, 0), 12));
                model.AddChild(Util.Cyl(0.15f, 0.15f, 0.12f, new Color("#e8d28a"), new Vector3(0, 1.2f, 0), 10));
                model.AddChild(Util.Box(new Vector3(0.14f, 0.09f, 0.08f), new Color("#212121"), new Vector3(0.05f, 0.52f, -0.17f)));
                break;
        }
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        time += dt;

        var p = Position;
        p.X += Speed * dt;
        if (p.X > WalkLimit) p.X = -WalkLimit;
        else if (p.X < -WalkLimit) p.X = WalkLimit;
        Position = p;
        Visible = Mathf.Abs(p.X) < VisibleLimit;

        if (Visible)
        {
            float s = Mathf.Sin(time * 8f + phase);
            legL.RotationDegrees = new Vector3(s * 35f, 0, 0);
            legR.RotationDegrees = new Vector3(-s * 35f, 0, 0);
            armL.RotationDegrees = new Vector3(-s * 30f, 0, 0);
            armR.RotationDegrees = new Vector3(s * 30f, 0, 0);
        }

        sayTimer -= dt;
        if (sayTimer <= 0f)
        {
            if (Visible && lines.Length > 0)
                SpeechBubble.SayOn(this, lines[Rng.Next(lines.Length)], 2.4f, 1.9f);
            sayTimer = 5f + (float)Rng.NextDouble() * 6f;
        }
    }
}

/// <summary>
/// The inside of a landmark: a corridor ten rows long. Walk in at row 0, dodge the crowd, and reach the far exit
/// at row 10. Bump into anyone and it's game over, just like traffic outside.
/// </summary>
public partial class Interior : Node3D
{
    public const int Rows = 10;          // row 0 = the foyer you walk into, row 10 = the far exit
    public const int HalfWidth = 6;      // you can stand on columns -6 .. 6
    static readonly int[] CrowdRows = { 1, 2, 4, 5, 7, 8, 9 };
    static readonly int[] RestRows = { 3, 6 };

    public InteriorTheme Theme { get; private set; }
    public string CrowdName => CrowdKindName(Theme.Crowd);

    readonly Random rng = new();
    readonly List<CrowdMember> crowd = new();
    readonly HashSet<(int, int)> blocked = new();

    // ---------- the themes ----------

    public static InteriorTheme ThemeFor(string key)
    {
        InteriorTheme T(string title, CrowdKind crowd, string floorA, string floorB, string wall, string accent) => new InteriorTheme
        {
            Title = title, Crowd = crowd,
            FloorA = new Color(floorA), FloorB = new Color(floorB), Wall = new Color(wall), Accent = new Color(accent)
        };

        return key switch
        {
            "sm" => T("SM CITY CEBU", CrowdKind.Shopper, "#ece8de", "#ddd8cb", "#e8eef7", "#0d47a1"),
            "parkmall" => T("PARKMALL", CrowdKind.Shopper, "#efe6d8", "#e0d4c0", "#fff3e0", "#e65100"),
            "ayala" => T("AYALA CENTER CEBU", CrowdKind.Shopper, "#e9eef0", "#d6dfe3", "#f4fafd", "#0057b8"),
            "furniture" => T("MANDAUE FURNITURE SHOWROOM", CrowdKind.Shopper, "#c9a06a", "#b98d56", "#d7b98e", "#6d4c41"),
            "usc" => T("USC CAMPUS", CrowdKind.Student, "#d8d1b0", "#cbc39c", "#f3e9c6", "#1b5e20"),
            "basilica" => T("BASILICA DEL SANTO NINO", CrowdKind.Churchgoer, "#cdbf9f", "#bdae8c", "#e6c58a", "#8d4b2f"),
            "cathedral" => T("CEBU METROPOLITAN CATHEDRAL", CrowdKind.Churchgoer, "#d4cdbd", "#c3bba8", "#efe6d0", "#c0602f"),
            "carcar_church" => T("ST. CATHERINE CHURCH", CrowdKind.Churchgoer, "#d4cdbd", "#c3bba8", "#f2e9d0", "#a8442a"),
            "oslob_church" => T("OSLOB PARISH CHURCH", CrowdKind.Churchgoer, "#cfd3d6", "#bfc4c8", "#cfd8dc", "#546e7a"),
            "airport" => T("MACTAN-CEBU AIRPORT", CrowdKind.Traveler, "#dfe6ea", "#cfd8dc", "#eceff1", "#01579b"),
            "shrine" => T("LAPU-LAPU SHRINE", CrowdKind.Tourist, "#c9bcae", "#b8aa9b", "#d7ccc8", "#5d4037"),
            "rotunda" => T("CARCAR ROTUNDA", CrowdKind.Tourist, "#cfc7b6", "#bdb5a2", "#e0dccf", "#455a64"),
            "whale_shark" => T("OSLOB WHALE SHARKS", CrowdKind.Tourist, "#9fd3e6", "#8ac3da", "#cfeaf5", "#01579b"),
            "sardine_run" => T("MOALBOAL SARDINE RUN", CrowdKind.Tourist, "#8fc7e0", "#7ab6d2", "#bfe3f2", "#01579b"),
            "dive_resort" => T("MOALBOAL DIVE RESORT", CrowdKind.Tourist, "#d9c28a", "#c9b177", "#e8d9a8", "#00695c"),
            "badian_resort" => T("BADIAN BEACH RESORT", CrowdKind.Tourist, "#d9c28a", "#c9b177", "#e8d9a8", "#00695c"),
            "kawasan_falls" => T("KAWASAN FALLS", CrowdKind.Tourist, "#9bb79a", "#88a688", "#cfe3cf", "#00838f"),
            _ => T("LANDMARK", CrowdKind.Tourist, "#d8d1b0", "#cbc39c", "#eeeeee", "#455a64")
        };
    }

    static string CrowdKindName(CrowdKind k) => k switch
    {
        CrowdKind.Shopper => "shopper",
        CrowdKind.Student => "student",
        CrowdKind.Churchgoer => "churchgoer",
        CrowdKind.Traveler => "traveler",
        _ => "tourist"
    };

    static string[] LinesFor(CrowdKind k) => k switch
    {
        CrowdKind.Shopper => new[] { "Sale! 50% off!", "Ate, magkano po ito?", "Saan po ang CR?", "Tabi po, may dala akong bag!", "Libre ba ang sample?", "Hay, ang haba ng pila!" },
        CrowdKind.Student => new[] { "May quiz pa tayo!", "Late na ako sa klase!", "Pa-share ng notes!", "Tara, kain muna tayo!", "Tabi po, may klase pa!", "Go USC!" },
        CrowdKind.Churchgoer => new[] { "Dasal muna tayo.", "Pagpalain po kayo!", "Tabi po, magsisimba ako.", "Sssh, tahimik po.", "Viva Sto. Nino!" },
        CrowdKind.Traveler => new[] { "Boarding na!", "Naku, naiwan ko ang ticket!", "Saan po ang gate?", "Ingat sa maleta ko!", "Hala, late na ako!" },
        _ => new[] { "Ang ganda dito!", "Pa-picture po!", "Magkano ang souvenir?", "Mabuhay ang Cebu!", "Ang init dito, ano?" }
    };

    // ---------- building ----------

    public void Init(InteriorTheme theme)
    {
        Theme = theme;
        BuildRoom();
        BuildProps();
        BuildCrowd();
    }

    void BuildRoom()
    {
        // floor: one strip per row, alternating colors
        for (int row = -2; row <= Rows + 2; row++)
            AddChild(Util.Box(new Vector3(18f, 0.2f, 1f), row % 2 == 0 ? Theme.FloorA : Theme.FloorB, new Vector3(0, -0.1f, -row)));

        // side walls with an accent trim, and shop doorways where the crowd walks in and out
        float length = Rows + 5;
        float centerZ = -Rows / 2f;
        foreach (int s in new[] { -1, 1 })
        {
            AddChild(Util.Box(new Vector3(0.5f, 1.2f, length), Theme.Wall, new Vector3(s * 7.25f, 0.6f, centerZ)));
            AddChild(Util.Box(new Vector3(0.56f, 0.12f, length), Theme.Accent, new Vector3(s * 7.25f, 1.2f, centerZ)));
            foreach (int row in CrowdRows)
                AddChild(Util.Box(new Vector3(0.56f, 0.9f, 0.8f), new Color("#2a2f3a"), new Vector3(s * 7.25f, 0.45f, -row)));
        }

        // back wall with the name of the place
        AddChild(Util.Box(new Vector3(15f, 1.2f, 0.5f), Theme.Wall, new Vector3(0, 0.6f, -(Rows + 2.3f))));
        AddChild(Util.Box(new Vector3(15.06f, 0.12f, 0.56f), Theme.Accent, new Vector3(0, 1.2f, -(Rows + 2.3f))));
        AddChild(new Label3D
        {
            Text = Theme.Title,
            FontSize = 72,
            PixelSize = 0.01f,
            OutlineSize = 14,
            Modulate = Colors.White,
            OutlineModulate = Theme.Accent,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
            Position = new Vector3(0, 2.4f, -(Rows + 1.6f))
        });

        // the way back to the street (row -1) and the far exit (row 10)
        AddMarker(-1, new Color("#ff9800"), "BACK TO STREET");
        AddMarker(Rows, new Color("#66bb6a"), "EXIT  +10");

        // warm lights along the corridor
        for (int row = 1; row <= Rows; row += 3)
            AddChild(new OmniLight3D
            {
                LightColor = new Color("#ffe2b0"),
                LightEnergy = 2.6f,
                OmniRange = 9f,
                ShadowEnabled = false,
                Position = new Vector3(0, 2.6f, -row)
            });
    }

    void AddMarker(int row, Color color, string text)
    {
        AddChild(Util.Glow(new Vector3(0.9f, 0.04f, 0.9f), color, new Vector3(0, 0.06f, -row), 1f, out _, 2.2f));
        AddChild(new Label3D
        {
            Text = text,
            FontSize = 36,
            PixelSize = 0.008f,
            OutlineSize = 10,
            Modulate = color,
            OutlineModulate = Colors.Black,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            NoDepthTest = true,
            Position = new Vector3(0, 1.2f, -row)
        });
    }

    // ---------- props in the two quiet rows (3 and 6): kiosks, planters, benches, pews ----------

    void BuildProps()
    {
        foreach (int row in RestRows)
        {
            int gap = rng.Next(-HalfWidth + 1, HalfWidth);          // a 3-wide opening that always stays free
            for (int x = -HalfWidth; x <= HalfWidth; x++)
            {
                if (Math.Abs(x - gap) <= 1) continue;
                if (rng.NextDouble() > 0.55) continue;

                Node3D prop = MakeProp(Theme.Crowd);
                prop.Position = new Vector3(x, 0, -row);
                AddChild(prop);
                blocked.Add((row, x));
            }
        }
    }

    Node3D MakeProp(CrowdKind kind)
    {
        int choice = rng.Next(3);
        var p = new Node3D();
        Color wood = new("#8d6e63");

        if (choice == 0)                       // planter
        {
            p.AddChild(Util.Box(new Vector3(0.7f, 0.4f, 0.7f), new Color("#6d4c41"), new Vector3(0, 0.2f, 0)));
            p.AddChild(Util.Box(new Vector3(0.55f, 0.55f, 0.55f), new Color("#2e7d32"), new Vector3(0, 0.68f, 0)));
        }
        else if (choice == 1)                  // bench / pew
        {
            p.AddChild(Util.Box(new Vector3(0.9f, 0.12f, 0.5f), wood, new Vector3(0, 0.4f, 0)));
            p.AddChild(Util.Box(new Vector3(0.9f, 0.5f, 0.1f), wood, new Vector3(0, 0.7f, 0.2f)));
            foreach (int sx in new[] { -1, 1 })
                p.AddChild(Util.Box(new Vector3(0.1f, 0.4f, 0.4f), new Color("#5d4037"), new Vector3(sx * 0.38f, 0.2f, 0)));
        }
        else                                   // kiosk / stall in the theme color
        {
            p.AddChild(Util.Box(new Vector3(0.8f, 0.5f, 0.6f), Theme.Wall, new Vector3(0, 0.25f, 0)));
            p.AddChild(Util.Box(new Vector3(0.95f, 0.07f, 0.75f), Theme.Accent, new Vector3(0, 1.0f, 0)));
            foreach (int sx in new[] { -1, 1 })
                p.AddChild(Util.Box(new Vector3(0.05f, 0.5f, 0.05f), new Color("#6d4c41"), new Vector3(sx * 0.4f, 0.75f, -0.25f)));
        }
        return p;
    }

    // ---------- the crowd ----------

    void BuildCrowd()
    {
        string[] lines = LinesFor(Theme.Crowd);
        foreach (int row in CrowdRows)
        {
            float dir = rng.Next(2) == 0 ? -1 : 1;
            float speed = dir * (0.9f + (float)rng.NextDouble() * 1.4f);
            int count = rng.Next(3, 6);
            float spacing = 15.2f / count, offset = (float)rng.NextDouble() * spacing;

            for (int i = 0; i < count; i++)
            {
                var member = new CrowdMember { Position = new Vector3(-7.6f + offset + i * spacing, 0, -row) };
                AddChild(member);
                member.Init(Theme.Crowd, speed, row, lines);
                crowd.Add(member);
            }
        }
    }

    // ---------- queries used by the game ----------

    public Vector3 CellPosition(int x, int row) => Position + new Vector3(x, 0, -row);

    public bool IsBlocked(int row, int x) => blocked.Contains((row, x));

    /// <summary>Who is the player touching (their kind, like "shopper")? Null if nobody.</summary>
    public string HitBy(Vector3 playerWorld)
    {
        float px = playerWorld.X - Position.X;
        int row = Mathf.RoundToInt(-(playerWorld.Z - Position.Z));
        foreach (var m in crowd)
            if (m.Visible && m.RowIndex == row && Mathf.Abs(m.Position.X - px) < m.HalfLen + 0.3f)
                return m.KindName;
        return null;
    }
}
