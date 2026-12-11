using System;
using System.IO;
using System.Text;

namespace GabeTaoHax
{
    internal static class Report
    {
        public static void WriteDump(Config cfg, string path)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("{\r\n");
            sb.Append("  \"time\": \"").Append(DateTime.Now.ToString("u")).Append("\",\r\n");
            sb.Append("  \"attached\": ").Append(GameData.Attached ? "true" : "false").Append(",\r\n");
            sb.Append("  \"status\": \"").Append(GameData.Status).Append("\",\r\n");
            sb.Append("  \"inGame\": ").Append(GameData.InGame ? "true" : "false").Append(",\r\n");
            sb.Append("  \"calibrated\": ").Append(GameData.Calibrated ? "true" : "false").Append(",\r\n");
            sb.Append("  \"scan\": \"").Append(GameData.ScanInfo).Append("\",\r\n");
            sb.Append("  \"localPawn\": \"0x").Append(GameData.LocalPawn.ToString("X")).Append("\",\r\n");
            sb.Append("  \"localIndex\": ").Append(GameData.LocalIndex).Append(",\r\n");
            sb.Append("  \"localTeam\": ").Append(GameData.LocalTeam).Append(",\r\n");
            sb.Append("  \"localHealth\": ").Append(GameData.LocalHealth).Append(",\r\n");
            sb.Append("  \"localLife\": ").Append(GameData.LocalLife).Append(",\r\n");
            sb.Append("  \"localOrigin\": \"").Append(GameData.LocalOrigin.ToString()).Append("\",\r\n");
            sb.Append("  \"eye\": \"").Append(GameData.Eye.ToString()).Append("\",\r\n");
            sb.Append("  \"viewAngles\": \"").Append(GameData.ViewAngles.ToString()).Append("\",\r\n");
            sb.Append("  \"matrixOk\": ").Append(GameData.MatrixOk ? "true" : "false").Append(",\r\n");
            sb.Append("  \"walked\": ").Append(GameData.Walked).Append(",\r\n");
            sb.Append("  \"hits\": ").Append(GameData.ScanHits).Append(",\r\n");
            sb.Append("  \"drawn\": ").Append(GameData.Drawn).Append(",\r\n");
            sb.Append("  \"sensitivity\": ").Append(GameData.Sensitivity.ToString("0.00")).Append(",\r\n");
            sb.Append("  \"aimReason\": \"").Append(Aim.LastReason).Append("\",\r\n");
            sb.Append("  \"aimTarget\": \"").Append(Aim.LastTarget).Append("\",\r\n");
            sb.Append("  \"aimDelta\": ").Append(Aim.LastDelta.ToString("0.00")).Append(",\r\n");
            sb.Append("  \"aimKey\": \"0x").Append(cfg.AimHoldKey.ToString("X")).Append("\",\r\n");
            sb.Append("  \"aimMode\": \"").Append(cfg.AimMode).Append("\",\r\n");
            sb.Append("  \"tracks\": [\r\n");

            Track[] players = GameData.Snapshot;
            for (int i = 0; i < players.Length; i++)
            {
                Track p = players[i];
                sb.Append("    { \"pawn\": \"0x").Append(p.Pawn.ToString("X"))
                  .Append("\", \"name\": \"").Append(p.Name)
                  .Append("\", \"team\": ").Append(p.Team)
                  .Append(", \"health\": ").Append(p.Health)
                  .Append(", \"life\": ").Append(p.Life)
                  .Append(", \"dormant\": ").Append(p.Dormant ? "true" : "false")
                  .Append(", \"distance\": ").Append(p.Distance.ToString("0.0"))
                  .Append(", \"origin\": \"").Append(p.Origin.ToString())
                  .Append("\", \"head\": \"").Append(p.Head.ToString())
                  .Append("\" }");
                if (i < players.Length - 1) sb.Append(',');
                sb.Append("\r\n");
            }

            sb.Append("  ]\r\n}\r\n");

            try
            {
                File.WriteAllText(path, sb.ToString());
                Log.Line("dump written " + players.Length);
            }
            catch (Exception ex) { Log.Line("dump failed: " + ex.Message); }
        }

        public static void HexDump(string path)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("hex dump ").Append(DateTime.Now.ToString("u")).Append("\r\n");
            sb.Append("localPawn 0x").Append(GameData.LocalPawn.ToString("X")).Append("\r\n");

            ulong target = GameData.LocalPawn != 0 ? GameData.LocalPawn : GameData.LocalController;
            if (target != 0)
            {
                byte[] bytes = GameData.ReadBytes(target, 0x60);
                if (bytes == null) sb.Append("read failed\r\n");
                else
                {
                    for (int row = 0; row < bytes.Length; row += 16)
                    {
                        sb.Append("+").Append(row.ToString("X4")).Append("  ");
                        for (int col = 0; col < 16 && row + col < bytes.Length; col++)
                            sb.Append(bytes[row + col].ToString("X2")).Append(' ');
                        sb.Append("\r\n");
                    }
                }
            }

            try { File.AppendAllText(path, sb.ToString()); } catch { }
        }
    }
}