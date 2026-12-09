using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace GabeTaoHax
{
    internal static class Offsets
    {
        public const int BakedBuild = 14201;

        // ---- entity field offsets (byte/ulong safe) ----
        public static ulong m_iHealth = 0x34C;
        public static ulong m_iMaxHealth = 0x348;
        public static ulong m_lifeState = 0x354;
        public static ulong m_iTeamNum = 0x3E7;
        public static ulong m_pGameSceneNode = 0x330;
        public static ulong m_vecAbsOrigin = 0xC8;
        public static ulong m_vecViewOffset = 0xF60;
        public static ulong m_vecOrigin = 0x138;
        public static ulong m_bDormant = 0x103;
        public static ulong m_modelState = 0x140;
        public static ulong m_hOwnerEntity = 0x520;
        public static ulong m_hController = 0x14BC;
        public static ulong m_hPlayerPawn = 0x92C;
        public static ulong m_iszPlayerName = 0x6FC;
        public static ulong m_entitySpottedState = 0x1EB8;
        public static ulong m_bSpotted = 0x8;
        public static ulong m_bSpottedByMask = 0xC;
        public static ulong m_flFlashDuration = 0x1510;
        public static ulong m_flFlashMaxAlpha = 0x150C;

        // ---- module offsets ----
        public static ulong dwEntityList = 0x27145B0;
        public static ulong dwGameEntitySystem_highestEntityIndex = 0x2120;
        public static ulong dwLocalPlayerPawn = 0x255EAB8;
        public static ulong dwLocalPlayerController = 0x2536300;
        public static ulong dwViewMatrix = 0x25643D0;
        public static ulong dwViewAngles = 0x2574BE8;
        public static ulong dwSensitivity = 0x255BC48;
        public static ulong dwSensitivity_sensitivity = 0x58;
        public static ulong dwBuildNumber = 0x6B2D18;
        public static ulong dwGameRules = 0x255E3F8;
        public static ulong dwGlobalVars = 0x222AAD0;
        public static ulong dwPlantedC4 = 0x24C4F68;

        public const int BoneArray = 0x80;

        private static readonly Dictionary<string, ulong> Net = new Dictionary<string, ulong>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, ulong> Flat = new Dictionary<string, ulong>(StringComparer.OrdinalIgnoreCase);

        public static void Load(string folder)
        {
            LoadNet(Path.Combine(folder, "offsets.json"));
            LoadSchema(Path.Combine(folder, "client_dll.json"));
            Apply();
        }

        private static void LoadNet(string path)
        {
            try
            {
                if (!File.Exists(path)) { Log.Line("MISSING offsets.json - baked offsets"); return; }
                using (JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path)))
                    Walk(doc.RootElement);
                Log.Line("offsets.json parsed: " + Net.Count);
            }
            catch (Exception ex) { Log.Line("offsets.json failed: " + ex.Message); }
        }

        private static void Walk(JsonElement element)
        {
            if (element.ValueKind != JsonValueKind.Object) return;
            foreach (JsonProperty prop in element.EnumerateObject())
            {
                if (prop.Value.ValueKind == JsonValueKind.Number) Net[prop.Name] = (ulong)prop.Value.GetInt64();
                else if (prop.Value.ValueKind == JsonValueKind.Object) Walk(prop.Value);
            }
        }

        private static void LoadSchema(string path)
        {
            try
            {
                if (!File.Exists(path)) { Log.Line("MISSING client_dll.json - baked fields"); return; }
                using (JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path)))
                {
                    if (doc.RootElement.ValueKind != JsonValueKind.Object) return;
                    foreach (JsonProperty module in doc.RootElement.EnumerateObject())
                    {
                        if (module.Value.ValueKind != JsonValueKind.Object) continue;
                        JsonElement classes;
                        if (module.Value.TryGetProperty("classes", out classes))
                        {
                            if (classes.ValueKind == JsonValueKind.Object) ReadClasses(classes);
                        }
                        else if (module.Name.IndexOf(".dll", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            ReadClasses(module.Value);
                        }
                    }
                }
                Log.Line("client_dll.json parsed: " + Flat.Count);
            }
            catch (Exception ex) { Log.Line("client_dll.json failed: " + ex.Message); }
        }

        private static void ReadClasses(JsonElement classes)
        {
            foreach (JsonProperty cls in classes.EnumerateObject())
            {
                if (cls.Value.ValueKind != JsonValueKind.Object) continue;
                JsonElement fields;
                if (!cls.Value.TryGetProperty("fields", out fields)) continue;
                if (fields.ValueKind != JsonValueKind.Object) continue;

                foreach (JsonProperty field in fields.EnumerateObject())
                {
                    ulong value;
                    if (field.Value.ValueKind == JsonValueKind.Number) value = (ulong)field.Value.GetInt64();
                    else if (field.Value.ValueKind == JsonValueKind.Object &&
                             (TryRead(field.Value, "offset", out value) || TryRead(field.Value, "value", out value))) { }
                    else continue;

                    if (value == 0) continue;
                    Flat[cls.Name + "." + field.Name] = value;
                }
            }
        }

        private static bool TryRead(JsonElement element, string name, out ulong value)
        {
            value = 0;
            JsonElement found;
            if (!element.TryGetProperty(name, out found)) return false;
            if (found.ValueKind != JsonValueKind.Number) return false;
            value = (ulong)found.GetInt64();
            return true;
        }

        private static ulong Pick(ulong fallback, params string[] keys)
        {
            for (int i = 0; i < keys.Length; i++)
            {
                ulong v;
                if (Flat.TryGetValue(keys[i], out v) && v > 0) return v;
            }
            return fallback;
        }

        private static ulong NetPick(ulong fallback, params string[] keys)
        {
            for (int i = 0; i < keys.Length; i++)
            {
                ulong v;
                if (Net.TryGetValue(keys[i], out v) && v > 0) return v;
            }
            return fallback;
        }

        private static void Apply()
        {
            m_iHealth = Pick(m_iHealth, "C_BaseEntity.m_iHealth");
            m_iMaxHealth = Pick(m_iMaxHealth, "C_BaseEntity.m_iMaxHealth");
            m_lifeState = Pick(m_lifeState, "C_BaseEntity.m_lifeState");
            m_iTeamNum = Pick(m_iTeamNum, "C_BaseEntity.m_iTeamNum");
            m_pGameSceneNode = Pick(m_pGameSceneNode, "C_BaseEntity.m_pGameSceneNode");
            m_vecAbsOrigin = Pick(m_vecAbsOrigin, "CGameSceneNode.m_vecAbsOrigin");
            m_vecViewOffset = Pick(m_vecViewOffset, "C_BaseModelEntity.m_vecViewOffset");
            m_bDormant = Pick(m_bDormant, "CGameSceneNode.m_bDormant");
            m_modelState = Pick(m_modelState, "CSkeletonInstance.m_modelState");
            m_hOwnerEntity = Pick(m_hOwnerEntity, "C_BaseEntity.m_hOwnerEntity");
            m_hController = Pick(m_hController, "C_BasePlayerPawn.m_hController");
            m_hPlayerPawn = Pick(m_hPlayerPawn, "CCSPlayerController.m_hPlayerPawn", "CBasePlayerController.m_hPawn");
            m_iszPlayerName = Pick(m_iszPlayerName, "CBasePlayerController.m_iszPlayerName");
            m_entitySpottedState = Pick(m_entitySpottedState, "C_CSPlayerPawn.m_entitySpottedState");
            m_bSpotted = Pick(m_bSpotted, "EntitySpottedState_t.m_bSpotted");
            m_bSpottedByMask = Pick(m_bSpottedByMask, "EntitySpottedState_t.m_bSpottedByMask");
            m_flFlashDuration = Pick(m_flFlashDuration, "C_CSPlayerPawnBase.m_flFlashDuration");
            m_flFlashMaxAlpha = Pick(m_flFlashMaxAlpha, "C_CSPlayerPawnBase.m_flFlashMaxAlpha");

            dwEntityList = NetPick(dwEntityList, "dwEntityList");
            dwGameEntitySystem_highestEntityIndex = NetPick(dwGameEntitySystem_highestEntityIndex, "dwGameEntitySystem_highestEntityIndex");
            dwLocalPlayerPawn = NetPick(dwLocalPlayerPawn, "dwLocalPlayerPawn");
            dwLocalPlayerController = NetPick(dwLocalPlayerController, "dwLocalPlayerController");
            dwViewMatrix = NetPick(dwViewMatrix, "dwViewMatrix");
            dwViewAngles = NetPick(dwViewAngles, "dwViewAngles");
            dwSensitivity = NetPick(dwSensitivity, "dwSensitivity");
            dwSensitivity_sensitivity = NetPick(dwSensitivity_sensitivity, "dwSensitivity_sensitivity");
            dwBuildNumber = NetPick(dwBuildNumber, "dwBuildNumber");
            dwGameRules = NetPick(dwGameRules, "dwGameRules");
            dwGlobalVars = NetPick(dwGlobalVars, "dwGlobalVars");
            dwPlantedC4 = NetPick(dwPlantedC4, "dwPlantedC4");

            Log.Line("offsets applied (build " + BakedBuild + ")");
        }
    }
}