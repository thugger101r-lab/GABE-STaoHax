using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace GabeTaoHax;

internal static class Report
{
    public static void Write(Snapshot s, Offsets o, Mem m, Config cfg, string scores, string layout)
    {
        try
        {
            var root = new Dictionary<string, object?>
            {
                ["time"] = DateTime.Now.ToString("u"),
                ["clientBase"] = $"0x{m.ClientBase:X}",
                ["offsetsSource"] = o.SourceReport,
                ["layoutScores"] = scores,
                ["layoutChosen"] = layout,
                ["listPtr"] = $"0x{s.ListPtr:X}",
                ["counts"] = new Dictionary<string, int>
                {
                    ["scan"] = s.Scanned,
                    ["ctrl"] = s.CtrlValid,
                    ["pawn"] = s.PawnResolved,
                    ["added"] = s.Added
                },
                ["localPawn"] = $"0x{s.LocalPawn:X}",
                ["localTeam"] = s.LocalTeam,
                ["localOrigin"] = s.LocalOrigin,
                ["viewAngles"] = s.ViewAngles,
                ["viewMatrix"] = s.ViewMatrix,
                ["boneOffsetUsed"] = $"0x{s.BoneOffsetUsed:X}",
                ["aimReason"] = s.AimReason,
                ["cfg"] = new Dictionary<string, object?>
                {
                    ["aimLock"] = cfg.AimLock,
                    ["aimHoldKey"] = $"0x{cfg.AimHoldKey:X2}",
                    ["aimMode"] = cfg.AimMode.ToString(),
                    ["aimFov"] = cfg.AimFov,
                    ["aimBone"] = cfg.AimBone.ToString(),
                    ["teamCheck"] = cfg.TeamCheck
                },
                ["players"] = BuildPlayers(s)
            };

            File.WriteAllText(Path.Combine(AppContext.BaseDirectory, "gabetoahax-dump.json"),
                JsonSerializer.Serialize(root, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex) { Log.Write("report failed: " + ex.Message); }
    }

    private static List<Dictionary<string, object?>> BuildPlayers(Snapshot s)
    {
        var list = new List<Dictionary<string, object?>>();
        foreach (var p in s.Players)
        {
            var d = new Dictionary<string, object?>
            {
                ["idx"] = p.Index,
                ["ctrl"] = $"0x{p.Controller:X}",
                ["pawn"] = $"0x{p.Pawn:X}",
                ["node"] = $"0x{p.SceneNode:X}",
                ["hp"] = p.Health,
                ["team"] = p.Team,
                ["life"] = p.LifeState,
                ["dormant"] = p.Dormant,
                ["spotted"] = p.Spotted,
                ["name"] = p.Name,
                ["dist"] = p.Distance,
                ["origin"] = p.Origin,
                ["head"] = p.Head,
                ["chest"] = p.Chest,
                ["pelvis"] = p.Pelvis
            };

            if (s.ViewMatrix != null)
            {
                if (W2S(p.Head, s.ViewMatrix, out var hs, out float hw)) { d["w2sHead"] = new { x = hs.X, y = hs.Y, w = hw }; }
                if (W2S(p.Origin, s.ViewMatrix, out var fs, out float fw)) { d["w2sFeet"] = new { x = fs.X, y = fs.Y, w = fw }; }
            }
            list.Add(d);
        }
        return list;
    }

    private static bool W2S(Vec3 p, float[] m, out Vec2 screen, out float w)
    {
        screen = default;
        w = m[12] * p.X + m[13] * p.Y + m[14] * p.Z + m[15];
        if (w < 0.01f) return false;
        float x = m[0] * p.X + m[1] * p.Y + m[2] * p.Z + m[3];
        float y = m[4] * p.X + m[5] * p.Y + m[6] * p.Z + m[7];
        screen = new Vec2(960f + 960f * (x / w), 540f - 540f * (y / w));
        return true;
    }
}