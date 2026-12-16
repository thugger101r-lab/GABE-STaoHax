using System;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace GabeTaoHax
{
    internal enum AimMode
    {
        Memory = 0,
        Mouse = 1
    }

    internal class Config
    {
        public bool WallEnabled { get; set; } = true;
        public bool AimEnabled { get; set; } = true;
        public bool Radar { get; set; } = true;
        public bool NoFlash { get; set; } = true;
        public bool TeamCheck { get; set; } = true;
        public bool EspName { get; set; } = true;
        public bool EspDistance { get; set; } = true;
        public bool FovCircle { get; set; } = true;

        public AimMode AimMode { get; set; } = AimMode.Mouse;
        public int AimHoldKey { get; set; } = 0x01;
        public string AimBone { get; set; } = "stomach";
        public float AimBoneOffset { get; set; } = 0f;
        public float AimFov { get; set; } = 4f;
        public float AimSmooth { get; set; } = 3.5f;
        public float AimMaxDistance { get; set; } = 8000f;
        public float AimDeadzone { get; set; } = 0.4f;
        public float Sensitivity { get; set; } = 0f;

        public int WallKey { get; set; } = 0x75;
        public int AimKey { get; set; } = 0x76;
        public int RadarKey { get; set; } = 0x77;
        public int NoFlashKey { get; set; } = 0x74;
        public int HideKey { get; set; } = 0x70;
        public int EndKey { get; set; } = 0x78;

        public int PanelLeft { get; set; } = 12;
        public int PanelTop { get; set; } = 0;
        public bool PanelHidden { get; set; }

        public float DrawDistance { get; set; } = 8000f;

        [JsonIgnore] public int BindSlot { get; set; }

        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions { WriteIndented = true };

        public static Config Load(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    Config cfg = JsonSerializer.Deserialize<Config>(File.ReadAllText(path), Options);
                    if (cfg != null)
                    {
                        if (cfg.AimHoldKey == 0 || cfg.AimHoldKey == 0x1B || cfg.AimHoldKey == 0x50) cfg.AimHoldKey = 0x01;
                        if (cfg.WallKey == 0) cfg.WallKey = 0x75;
                        if (cfg.AimKey == 0) cfg.AimKey = 0x76;
                        if (cfg.RadarKey == 0) cfg.RadarKey = 0x77;
                        if (cfg.NoFlashKey == 0) cfg.NoFlashKey = 0x74;
                        if (cfg.HideKey == 0) cfg.HideKey = 0x70;
                        if (cfg.EndKey == 0) cfg.EndKey = 0x78;
                        if (cfg.AimDeadzone <= 0) cfg.AimDeadzone = 0.4f;
                        if (cfg.AimSmooth < 1f) cfg.AimSmooth = 3.5f;
                        if (cfg.AimFov <= 0) cfg.AimFov = 4f;
                        if (cfg.AimMaxDistance < 1000f) cfg.AimMaxDistance = 8000f;
                        if (cfg.DrawDistance < 500f) cfg.DrawDistance = 8000f;
                        if (string.IsNullOrEmpty(cfg.AimBone)) cfg.AimBone = "stomach";
                        if (cfg.PanelLeft < 0) cfg.PanelLeft = 12;
                        return cfg;
                    }
                }
            }
            catch { }
            return new Config();
        }

        public void Save(string path)
        {
            try { File.WriteAllText(path, JsonSerializer.Serialize(this, Options)); } catch { }
        }
    }
}