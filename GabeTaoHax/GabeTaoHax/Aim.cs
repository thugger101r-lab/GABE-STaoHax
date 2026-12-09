using System;

namespace GabeTaoHax
{
    internal static class Aim
    {
        public static string LastReason = "-";
        public static string LastTarget = "-";
        public static float LastDelta;

        private const float DegreesPerCountAtSens1 = 0.022f;
        private const float FallbackSensitivity = 2.5f;

        public static void Tick(Config cfg)
        {
            LastTarget = "-";
            LastDelta = 0f;

            if (!cfg.AimEnabled) { LastReason = "disabled"; return; }
            if (!GameData.Attached) { LastReason = "no process"; return; }
            if (!GameData.InGame) { LastReason = "not in game"; return; }
            if (GameData.LocalTeam < 2) { LastReason = "no team"; return; }
            if (!Native.KeyDown(cfg.AimHoldKey)) { LastReason = "key up"; return; }
            if (cfg.AimMode == AimMode.Mouse && !Native.IsForeground(GameData.ProcessId)) { LastReason = "not focused"; return; }

            Track[] players = GameData.Snapshot;
            if (players.Length == 0) { LastReason = "no players"; return; }

            int bone = Bones.FromName(cfg.AimBone);
            Vec3 eye = GameData.Eye;
            if (!eye.Valid) { LastReason = "no eye"; return; }

            Track best = null;
            float bestDelta = float.MaxValue;
            Vec2 bestAngle = default(Vec2);

            for (int i = 0; i < players.Length; i++)
            {
                Track p = players[i];
                if (p.Pawn == GameData.LocalPawn) continue;
                if (p.Health < 1) continue;
                if (p.Team == GameData.LocalTeam) continue;
                if (p.Distance > cfg.AimMaxDistance) continue;

                Vec3 point = p.Head;
                Vec3 bonePoint;
                if (GameData.BonePoint(p.Node, p.Origin, bone, out bonePoint)) point = bonePoint;
                if (!point.Valid) continue;

                point.Z += cfg.AimBoneOffset;

                Vec2 angle = CalcAngle(eye, point);
                float delta = AngularDelta(GameData.ViewAngles, angle);
                if (delta > cfg.AimFov) continue;

                if (delta < bestDelta)
                {
                    bestDelta = delta;
                    best = p;
                    bestAngle = angle;
                }
            }

            if (best == null) { LastReason = "no target in fov"; return; }

            LastTarget = best.Name.Length > 0 ? best.Name : "0x" + best.Pawn.ToString("X");
            LastDelta = bestDelta;

            if (bestDelta < cfg.AimDeadzone) { LastReason = "locked"; return; }

            float smooth = Math.Max(1f, cfg.AimSmooth);
            float stepPitch = NormAngle(bestAngle.X - GameData.ViewAngles.X) / smooth;
            float stepYaw = NormAngle(bestAngle.Y - GameData.ViewAngles.Y) / smooth;

            if (cfg.AimMode == AimMode.Memory)
            {
                float pitch = Math.Clamp(GameData.ViewAngles.X + stepPitch, -89f, 89f);
                float yaw = NormAngle(GameData.ViewAngles.Y + stepYaw);

                byte[] data = new byte[8];
                BitConverter.GetBytes(pitch).CopyTo(data, 0);
                BitConverter.GetBytes(yaw).CopyTo(data, 4);
                GameData.WriteBytes(GameData.ViewAnglesAddress, data);
            }
            else
            {
                float sens = cfg.Sensitivity > 0f ? cfg.Sensitivity : GameData.Sensitivity;
                if (sens <= 0f) sens = FallbackSensitivity;

                float perCount = DegreesPerCountAtSens1 * sens;
                int dx = (int)Math.Round(-stepYaw / perCount);
                int dy = (int)Math.Round(stepPitch / perCount);

                if (dx != 0 || dy != 0)
                    Native.mouse_event(Native.MOUSEEVENTF_MOVE, dx, dy, 0, UIntPtr.Zero);
            }

            LastReason = "ok";
        }

        public static Vec2 CalcAngle(Vec3 from, Vec3 to)
        {
            Vec3 delta = to - from;
            float length = delta.Length2D;
            Vec2 angle = new Vec2();
            angle.X = (float)(Math.Atan2(-delta.Z, length) * 180.0 / Math.PI);
            angle.Y = (float)(Math.Atan2(delta.Y, delta.X) * 180.0 / Math.PI);
            return angle;
        }

        public static float AngularDelta(Vec2 a, Vec2 b)
        {
            float dx = NormAngle(a.X - b.X);
            float dy = NormAngle(a.Y - b.Y);
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        public static float NormAngle(float angle)
        {
            while (angle > 180f) angle -= 360f;
            while (angle < -180f) angle += 360f;
            return angle;
        }
    }
}