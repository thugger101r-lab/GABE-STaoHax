using System;
using System.Collections.Generic;
using System.Text;

namespace GabeTaoHax
{
    internal sealed class Track
    {
        public ulong Pawn;
        public ulong Node;
        public string Name = "";
        public int Health;
        public int Team;
        public int Life;
        public bool Dormant;
        public bool Seen;
        public int Misses;
        public Vec3 Origin;
        public Vec3 Head;
        public float Distance;
    }

    internal static class GameData
    {
        public const float UnitsPerMeter = 52.49f;

        // Absolute ceiling for a list walk. Real matches never get near this.
        const int MaxScan = 0x4000;
        const int ChunkSlots = 0x200;
        const int MaxChunks = MaxScan >> 9;
        const int MinChunks = 4;
        const int EmptyRun = 12;

        // Baked layout for the current client build.
        const int BakedChunkOff = 0x10;
        const int BakedStride = 0x70;
        const int BakedEntOff = 0x00;

        static readonly int[] ChunkOffs = { 0x10, 0x8, 0x0, 0x18, 0x20, 0x28 };
        static readonly int[] Strides = { 0x70, 0x78, 0x80, 0x68, 0x88, 0x90, 0x60, 0xA0, 0x50, 0xB0 };
        static readonly int[] EntOffs = { 0x00, 0x08, 0x10, 0x18, 0x20, 0x28, 0x30, 0x38, 0x40, 0x48 };

        static IntPtr _handle = IntPtr.Zero;
        static int _pid;
        static ulong _base;
        static ulong _engine;
        static int _buildTick;
        static int _buildWarned;
        static int _pidTick;

        static int _chunkOff = BakedChunkOff;
        static int _stride = BakedStride;
        static int _entOff = BakedEntOff;
        static int _cooldown;
        static int _attempts;
        static int _localMiss;
        static ulong _list;
        static ulong _lastList;
        static ulong _lastPawn;
        static ulong _lastCtrl;

        static ulong _chunk0;
        static int _chunk0Off = -1;

        static readonly float[] _matrix = new float[16];
        static readonly object _matrixLock = new object();
        static volatile bool _matrixOk;
        static volatile Track[] _snap = new Track[0];

        static int _scanTick;
        const int ScanEvery = 4;
        static int _discoverTick;
        const int DiscoverEvery = 8;

        public static int RejTeam;
        public static int RejHp;
        public static int RejNode;
        public static int RejOrigin;
        public static int RejCtrl;
        public static int RejRound;
        public static int RejWeak;

        public static bool Attached { get; private set; }
        public static int ProcessId { get { return _pid; } }
        public static bool InGame { get { return LocalPawn != 0; } }
        public static string Status { get; private set; } = "idle";
        public static bool Calibrated { get; private set; }
        public static ulong LocalPawn { get; private set; }
        public static ulong LocalController { get; private set; }
        public static ulong LocalNode { get; private set; }
        public static int LocalTeam { get; private set; }
        public static int LocalHealth { get; private set; }
        public static int LocalLife { get; private set; }
        public static int LocalIndex { get; private set; } = -1;
        public static Vec3 LocalOrigin { get; private set; }
        public static Vec3 Eye { get; private set; }
        public static Vec2 ViewAngles { get; private set; }
        public static float Sensitivity { get; private set; }
        public static int Build { get; private set; }
        public static int Walked { get; private set; }
        public static int ScanHits { get; private set; }
        public static int Drawn { get; set; }
        public static bool MatrixOk { get { return _matrixOk; } }
        public static bool TeamFilter { get { return LocalTeam >= 2 && LocalTeam <= 3; } }
        public static ulong ViewAnglesAddress { get { return _base + Offsets.dwViewAngles; } }
        public static Vec3 EyePosition { get { return Eye; } }
        public static int TrackedCount { get { return _snap.Length; } }
        public static Track[] Snapshot { get { return _snap; } }
        public static List<Track> Players { get; } = new List<Track>();

        public static float[] MatrixCopy()
        {
            float[] copy = new float[16];
            lock (_matrixLock) Array.Copy(_matrix, copy, 16);
            return copy;
        }

        static readonly Dictionary<ulong, Track> _byPawn = new Dictionary<ulong, Track>();

        // ------------------------------------------------------------------ helpers
        static bool ValidPtr(ulong p) { return p > 0x10000 && p < 0x7FFFFFFFFFFF; }

        static bool Plausible(Vec3 v)
        {
            if (v.X == 0f && v.Y == 0f && v.Z == 0f) return false;
            if (Math.Abs(v.X) > 20000f || Math.Abs(v.Y) > 20000f) return false;
            if (v.Z < -4000f || v.Z > 4000f) return false;
            return true;
        }

        public static bool PlausibleBone(Vec3 origin, Vec3 b)
        {
            float dx = b.X - origin.X, dy = b.Y - origin.Y, dz = b.Z - origin.Z;
            if (dx * dx + dy * dy > 1600f) return false;
            if (dz < -25f || dz > 95f) return false;
            return true;
        }

        public static byte[] ReadBytes(ulong addr, int size)
        {
            byte[] buf = new byte[size];
            for (int attempt = 0; attempt < 2; attempt++)
            {
                int read;
                if (Native.ReadProcessMemory(_handle, addr, buf, size, out read))
                {
                    if (read == size) return buf;
                    if (read > 0) { Array.Resize(ref buf, read); return buf; }
                }
            }
            return null;
        }

        public static bool WriteBytes(ulong addr, byte[] data)
        {
            int written;
            return Native.WriteProcessMemory(_handle, addr, data, data.Length, out written) && written == data.Length;
        }

        static ulong ReadPtr(ulong addr)
        {
            byte[] b = ReadBytes(addr, 8);
            if (b == null || b.Length < 8) return 0;
            return BitConverter.ToUInt64(b, 0);
        }

        static int ReadInt(ulong addr)
        {
            byte[] b = ReadBytes(addr, 4);
            if (b == null || b.Length < 4) return 0;
            return BitConverter.ToInt32(b, 0);
        }

        static byte ReadByte(ulong addr)
        {
            byte[] b = ReadBytes(addr, 1);
            if (b == null || b.Length < 1) return 0;
            return b[0];
        }

        static float ReadFloat(ulong addr)
        {
            byte[] b = ReadBytes(addr, 4);
            if (b == null || b.Length < 4) return 0f;
            return BitConverter.ToSingle(b, 0);
        }

        static Vec3 ReadVec(ulong addr)
        {
            byte[] b = ReadBytes(addr, 12);
            if (b == null || b.Length < 12) return default;
            return new Vec3(BitConverter.ToSingle(b, 0), BitConverter.ToSingle(b, 4), BitConverter.ToSingle(b, 8));
        }

        static Vec2 ReadAngles(ulong addr)
        {
            byte[] b = ReadBytes(addr, 8);
            if (b == null || b.Length < 8) return default;
            return new Vec2(BitConverter.ToSingle(b, 0), BitConverter.ToSingle(b, 4));
        }

        // UTF-8, non-ASCII tolerated. A player name must never disqualify a pawn.
        static string ReadString(ulong addr, int max)
        {
            byte[] b = ReadBytes(addr, max);
            if (b == null || b.Length == 0) return "";

            int len = 0;
            while (len < b.Length && b[len] != 0) len++;
            if (len == 0) return "";

            string s = Encoding.UTF8.GetString(b, 0, len);
            StringBuilder sb = new StringBuilder(s.Length);
            foreach (char c in s)
            {
                if (c < 32) continue;
                sb.Append(c);
            }
            return sb.ToString().Trim();
        }

        static bool Printable(string s) { return !string.IsNullOrEmpty(s); }

        // ------------------------------------------------------------------ attach
        public static void Detach()
        {
            if (_handle != IntPtr.Zero) { Native.CloseHandle(_handle); _handle = IntPtr.Zero; }
            Attached = false;
            Status = "idle";
            _base = 0;
            _engine = 0;
            _list = 0;
            _lastList = 0;
            _lastPawn = 0;
            _lastCtrl = 0;
            _chunk0 = 0;
            _chunk0Off = -1;
            LocalPawn = 0;
            LocalController = 0;
            LocalIndex = -1;
            Calibrated = false;
            Players.Clear();
            _byPawn.Clear();
            _snap = new Track[0];
        }

        static bool TryAttach()
        {
            foreach (System.Diagnostics.Process p in System.Diagnostics.Process.GetProcessesByName("cs2"))
            {
                IntPtr h = Native.OpenProcess(p.Id);
                if (h == IntPtr.Zero) continue;
                _handle = h;
                _pid = p.Id;
                Attached = true;
                _base = 0;
                _engine = 0;
                Log.Line("attached pid " + _pid);
                return true;
            }
            return false;
        }

        static bool ProcessAlive()
        {
            try { System.Diagnostics.Process.GetProcessById(_pid); return true; }
            catch { return false; }
        }

        // ------------------------------------------------------------------ world
        static void CheckWorld(ulong list, ulong pawn, ulong ctrl)
        {
            bool listChanged = list != _lastList;
            bool pawnChanged = pawn != _lastPawn;

            if (!listChanged && !pawnChanged && ctrl == _lastCtrl) return;

            if (listChanged)
            {
                Log.Line("world changed");
                Players.Clear();
                _byPawn.Clear();
                _snap = new Track[0];
                LocalIndex = -1;
                _localMiss = 0;
                _chunk0 = 0;
                _chunk0Off = -1;
            }
            else if (pawnChanged)
            {
                Players.Clear();
                _byPawn.Clear();
                _snap = new Track[0];
                LocalIndex = -1;
            }

            _lastList = list;
            _lastPawn = pawn;
            _lastCtrl = ctrl;
        }

        // ------------------------------------------------------------------ slots
        static ulong AddrOf(int chunkOff, int stride, int entOff, int idx)
        {
            if (!ValidPtr(_list) || idx < 0 || idx >= MaxScan) return 0;
            ulong chunk = ReadPtr(_list + (ulong)chunkOff + (ulong)((idx >> 9) * 8));
            if (!ValidPtr(chunk)) return 0;
            return chunk + (ulong)(idx & 0x1FF) * (ulong)stride + (ulong)entOff;
        }

        static ulong SlotAddr(int idx) { return AddrOf(_chunkOff, _stride, _entOff, idx); }

        static void Lock(int chunkOff, int stride, int entOff, int idx)
        {
            _chunkOff = chunkOff;
            _stride = stride;
            _entOff = entOff;
            LocalIndex = idx;
            Calibrated = true;
            _localMiss = 0;
            _cooldown = 0;
            Log.Line("layout OK chunkOff=0x" + chunkOff.ToString("X") + " stride=0x" + stride.ToString("X") +
                     " entOff=0x" + entOff.ToString("X") + " idx=" + idx);
        }

        // Layout is build-level, not match-level: an index mismatch is normal
        // (respawn, spectate, new match) and must not throw the layout away.
        static bool VerifyLayout()
        {
            if (!Calibrated) return false;
            if (LocalIndex < 0) return true;
            ulong addr = SlotAddr(LocalIndex);
            if (addr == 0) { LocalIndex = -1; return true; }
            if (ReadPtr(addr) != LocalPawn) LocalIndex = -1;
            return true;
        }

        // The local controller always knows its own pawn slot. One read beats
        // a full search, and it is correct the instant you respawn.
        static void SyncIndex()
        {
            if (LocalPawn == 0 || !ValidPtr(LocalController)) return;

            int h = ReadInt(LocalController + Offsets.m_hPlayerPawn);
            int want = h & 0x7FFF;
            if (h == 0 || want <= 0 || want >= MaxScan) return;

            ulong a = SlotAddr(want);
            if (a != 0 && ReadPtr(a) == LocalPawn) LocalIndex = want;
        }

        // ------------------------------------------------------------------ chunk reads
        // Short reads advance instead of aborting: one flaky page must not make
        // the rest of the chunk invisible for the whole scan.
        static byte[] ReadBlock(ulong chunk, int total)
        {
            const int piece = 0x4000;
            byte[] all = new byte[total];
            int got = 0;
            while (got < total)
            {
                int n = Math.Min(piece, total - got);
                byte[] part = ReadBytes(chunk + (ulong)got, n);
                if (part == null || part.Length == 0) break;
                Buffer.BlockCopy(part, 0, all, got, part.Length);
                got += part.Length;
            }
            if (got == 0) return null;
            if (got == total) return all;
            Array.Resize(ref all, got);
            return all;
        }

        static ulong ChunkAt(int chunkOff, int c)
        {
            if (!ValidPtr(_list)) return 0;

            if (c == 0)
            {
                // Chunk 0 is reallocated when the list grows, so the cached copy
                // goes stale and points at freed memory. Re-read it every time.
                ulong live = ReadPtr(_list + (ulong)chunkOff);
                if (ValidPtr(live)) { _chunk0 = live; _chunk0Off = chunkOff; return live; }
                return _chunk0Off == chunkOff ? _chunk0 : 0;
            }

            return ReadPtr(_list + (ulong)chunkOff + (ulong)(c * 8));
        }

        static int FindSlot(int chunkOff, int stride, int entOff, ulong pawn)
        {
            if (!ValidPtr(_list)) return -1;

            int size = Math.Min(ChunkSlots * stride, 0x20000);
            int empty = 0;
            bool seenChunk = false;

            for (int c = 0; c < MaxChunks; c++)
            {
                ulong chunk = ChunkAt(chunkOff, c);
                if (!ValidPtr(chunk))
                {
                    // Never give up on the first few chunks; one bad pointer read
                    // used to abort the whole scan. Real matches allocate sparsely
                    // at the top of the list, so a short empty run means nothing.
                    if (c >= MinChunks && seenChunk && ++empty >= EmptyRun) break;
                    continue;
                }

                seenChunk = true;
                empty = 0;

                byte[] block = ReadBlock(chunk, size);
                if (block == null) continue;

                for (int s = 0; s < ChunkSlots; s++)
                {
                    int off = s * stride + entOff;
                    if (off + 8 > block.Length) break;
                    if (BitConverter.ToUInt64(block, off) == pawn) return (c << 9) + s;
                }
            }
            return -1;
        }

        static void FailLog(string why)
        {
            _attempts++;
            if (_attempts % 100 == 1)
                Log.Line("layout FAIL #" + _attempts + " why=" + why +
                         " list=0x" + _list.ToString("X") + " pawn=0x" + LocalPawn.ToString("X") +
                         " lay=0x" + _chunkOff.ToString("X") + "/0x" + _stride.ToString("X"));
        }

        // The baked layout is correct for this build. Trust it even when the pawn
        // is still unpopulated, and only search when it genuinely stops matching.
        static bool DiscoverLayout()
        {
            if (_cooldown > 0) { _cooldown--; return false; }
            if (!ValidPtr(_list)) { _cooldown = 3; FailLog("list"); return false; }

            ulong pawn = LocalPawn;

            if (!ValidPtr(pawn))
            {
                Lock(_chunkOff, _stride, _entOff, -1);
                return true;
            }

            // 1. controller tells us the index, so only probe slots
            if (ValidPtr(LocalController))
            {
                int h = ReadInt(LocalController + Offsets.m_hPlayerPawn);
                int want = h & 0x7FFF;
                if (h != 0 && want > 0 && want < MaxScan)
                {
                    foreach (int co in ChunkOffs)
                        foreach (int s in Strides)
                            foreach (int e in EntOffs)
                            {
                                ulong a = AddrOf(co, s, e, want);
                                if (a != 0 && ReadPtr(a) == pawn) { Lock(co, s, e, want); return true; }
                            }
                }
            }

            // 2. baked layout, full search
            int idx = FindSlot(_chunkOff, _stride, _entOff, pawn);
            if (idx >= 0) { Lock(_chunkOff, _stride, _entOff, idx); return true; }

            // 3. other chunk offsets on the baked stride
            foreach (int co in ChunkOffs)
            {
                idx = FindSlot(co, _stride, _entOff, pawn);
                if (idx >= 0) { Lock(co, _stride, _entOff, idx); return true; }
            }

            // 4. other strides on the baked chunk offset
            foreach (int s in Strides)
            {
                if (s == _stride) continue;
                idx = FindSlot(_chunkOff, s, _entOff, pawn);
                if (idx >= 0) { Lock(_chunkOff, s, _entOff, idx); return true; }
            }

            _cooldown = 3;
            FailLog("nomatch");
            return false;
        }

        // ------------------------------------------------------------------ bones
        public static bool BonePoint(ulong node, Vec3 origin, int bone, out Vec3 point)
        {
            point = default;
            if (!ValidPtr(node) || bone < 0 || bone >= Bones.Count) return false;

            ulong bones = ReadPtr(node + Offsets.m_modelState + Bones.BoneArray);
            if (!ValidPtr(bones)) return false;

            Vec3 b = ReadVec(bones + (ulong)(bone * Bones.Stride));
            if (!PlausibleBone(origin, b)) return false;

            point = b;
            return true;
        }

        static Vec3 HeadPoint(ulong pawn, ulong node, Vec3 origin)
        {
            Vec3 b;
            if (BonePoint(node, origin, Bones.Head, out b)) return b;

            Vec3 off = ReadVec(pawn + Offsets.m_vecViewOffset);
            Vec3 v = new Vec3(origin.X + off.X, origin.Y + off.Y, origin.Z + off.Z);
            if (PlausibleBone(origin, v)) return v;

            return new Vec3(origin.X, origin.Y, origin.Z + 64f);
        }

        // ------------------------------------------------------------------ scan
        // Two independent identity proofs. The controller's own pawn handle is the
        // primary; the pawn's owner handle is the fallback when the controller is
        // momentarily stale (side switch, respawn, re-point).
        static bool TryPawn(ulong p, int idx, out Track t)
        {
            t = null;
            if (!ValidPtr(p)) return false;

            int team = ReadByte(p + Offsets.m_iTeamNum);
            if (team < 2 || team > 3) { RejTeam++; return false; }

            // 0 is a dead body; the pawn, node and origin are still good.
            int health = ReadInt(p + Offsets.m_iHealth);
            if (health < 0 || health > 100) { RejHp++; return false; }

            ulong node = ReadPtr(p + Offsets.m_pGameSceneNode);
            if (!ValidPtr(node)) { RejNode++; return false; }

            Vec3 org = ReadVec(node + Offsets.m_vecAbsOrigin);
            if (!Plausible(org)) { RejOrigin++; return false; }

            int ctrl = ReadInt(p + Offsets.m_hController);
            if (ctrl == 0) { RejCtrl++; return false; }

            ulong caddr = SlotAddr(ctrl & 0x7FFF);
            if (caddr == 0) { RejCtrl++; return false; }
            ulong cptr = ReadPtr(caddr);
            if (!ValidPtr(cptr)) { RejCtrl++; return false; }

            bool roundTrip = (ReadInt(cptr + Offsets.m_hPlayerPawn) & 0x7FFF) == idx;
            if (!roundTrip)
            {
                if (ReadInt(p + Offsets.m_hOwnerEntity) != ctrl) { RejRound++; return false; }
                RejWeak++;
            }

            // Name is decoration: never let it disqualify a proven pawn.
            string name = ReadString(cptr + Offsets.m_iszPlayerName, 32);
            if (name.Length == 0) name = "0x" + p.ToString("X");

            t = new Track
            {
                Pawn = p,
                Node = node,
                Name = name,
                Team = team,
                Health = health,
                Life = ReadByte(p + Offsets.m_lifeState),
                Dormant = ReadByte(node + Offsets.m_bDormant) != 0,
                Origin = org,
                Head = HeadPoint(p, node, org)
            };
            return true;
        }

        static void Rescan()
        {
            Walked = 0;
            ScanHits = 0;
            RejTeam = RejHp = RejNode = RejOrigin = RejCtrl = RejRound = RejWeak = 0;

            if (!ValidPtr(_list)) { _snap = new Track[0]; return; }

            foreach (Track t in Players) t.Seen = false;

            int size = Math.Min(ChunkSlots * _stride, 0x20000);
            int empty = 0;
            bool seenChunk = false;
            bool sawLocal = false;

            for (int c = 0; c < MaxChunks; c++)
            {
                ulong chunk = ChunkAt(_chunkOff, c);
                if (!ValidPtr(chunk))
                {
                    if (c >= MinChunks && seenChunk && ++empty >= EmptyRun) break;
                    continue;
                }

                seenChunk = true;
                empty = 0;

                byte[] block = ReadBlock(chunk, size);
                if (block == null) continue;

                for (int s = 0; s < ChunkSlots; s++)
                {
                    int off = s * _stride + _entOff;
                    if (off + 8 > block.Length) break;

                    ulong p = BitConverter.ToUInt64(block, off);
                    if (!ValidPtr(p)) continue;

                    int idx = (c << 9) + s;
                    Walked++;

                    if (p == LocalPawn) { LocalIndex = idx; sawLocal = true; }

                    Track t;
                    if (!TryPawn(p, idx, out t)) continue;

                    t.Distance = (float)Math.Sqrt(
                        Math.Pow(t.Origin.X - LocalOrigin.X, 2) +
                        Math.Pow(t.Origin.Y - LocalOrigin.Y, 2) +
                        Math.Pow(t.Origin.Z - LocalOrigin.Z, 2));

                    Track ex;
                    if (_byPawn.TryGetValue(p, out ex))
                    {
                        ex.Node = t.Node; ex.Name = t.Name; ex.Team = t.Team;
                        ex.Health = t.Health; ex.Life = t.Life; ex.Dormant = t.Dormant;
                        ex.Origin = t.Origin; ex.Head = t.Head; ex.Distance = t.Distance;
                        ex.Seen = true; ex.Misses = 0;
                    }
                    else
                    {
                        t.Seen = true;
                        _byPawn[p] = t;
                        Players.Add(t);
                    }
                    ScanHits++;
                }
            }

            // Lost the index (respawn / spectate). The controller usually hands it
            // back for free; the search is only a fallback.
            if (!sawLocal && LocalPawn != 0 && LocalIndex < 0)
            {
                SyncIndex();
                if (LocalIndex >= 0) sawLocal = true;
                else
                {
                    int found = FindSlot(_chunkOff, _stride, _entOff, LocalPawn);
                    if (found >= 0) { LocalIndex = found; sawLocal = true; }
                }
            }

            // Only a genuinely broken layout earns a rediscovery, and only while
            // alive. A corpse is not in the list, so a dead player would otherwise
            // burn the counter and throw away a perfectly good layout.
            if (LocalPawn != 0)
            {
                bool alive = LocalHealth > 0 && LocalLife == 0;

                if (sawLocal) _localMiss = 0;
                else if (alive && ++_localMiss > 4000)
                {
                    Log.Line("layout stale - rediscover (lay=0x" + _chunkOff.ToString("X") + "/0x" +
                             _stride.ToString("X") + ")");
                    Calibrated = false;
                    LocalIndex = -1;
                    _localMiss = 0;
                    _attempts = 0;
                    _chunk0 = 0;
                    _chunk0Off = -1;
                }
            }

            // Alive-but-unseen tracks get the normal grace. Dead ones go straight
            // away, otherwise a corpse sits in the list for its whole lifetime.
            for (int i = Players.Count - 1; i >= 0; i--)
            {
                Track t = Players[i];
                if (t.Seen && t.Health > 0) continue;
                t.Misses++;
                if (t.Misses > (t.Health > 0 ? 3 : 1)) { _byPawn.Remove(t.Pawn); Players.RemoveAt(i); }
            }

            _snap = Players.ToArray();
        }

        // ------------------------------------------------------------------ features
        public static void ApplyRadar()
        {
            if (!Attached || !Calibrated || LocalPawn == 0 || LocalIndex < 0) return;

            uint mask = 1u << (LocalIndex & 31);
            int word = LocalIndex >> 5;

            for (int i = 0; i < _snap.Length; i++)
            {
                Track t = _snap[i];
                if (t.Team == LocalTeam) continue;

                ulong spotted = t.Pawn + Offsets.m_entitySpottedState;
                WriteBytes(spotted + Offsets.m_bSpotted, new byte[] { 1 });
                WriteBytes(spotted + Offsets.m_bSpottedByMask + (ulong)(word * 4), BitConverter.GetBytes(mask));
            }
        }

        public static void ApplyNoFlash()
        {
            if (LocalPawn == 0) return;
            if (ReadFloat(LocalPawn + Offsets.m_flFlashDuration) > 0.01f)
                WriteBytes(LocalPawn + Offsets.m_flFlashDuration, BitConverter.GetBytes(0f));
        }

        // ------------------------------------------------------------------ reads
        static void ReadBuild()
        {
            if (_engine == 0 || ++_buildTick % 120 == 0)
                _engine = Native.ModuleBase(_pid, "engine2.dll");
            if (_engine == 0) return;

            int b = ReadInt(_engine + Offsets.dwBuildNumber);
            if (b > 0) Build = b;
        }

        static void ReadMatrix()
        {
            byte[] b = ReadBytes(_base + Offsets.dwViewMatrix, 64);
            if (b == null || b.Length < 64) { _matrixOk = false; return; }

            float[] tmp = new float[16];
            float sum = 0f;
            for (int i = 0; i < 16; i++)
            {
                tmp[i] = BitConverter.ToSingle(b, i * 4);
                sum += Math.Abs(tmp[i]);
            }

            bool ok = sum > 1f && Math.Abs(tmp[15]) > 0.0001f &&
                      !float.IsNaN(tmp[15]) && !float.IsInfinity(tmp[15]);

            lock (_matrixLock) Array.Copy(tmp, _matrix, 16);
            _matrixOk = ok;
        }

        static void ReadSensitivity()
        {
            float v = ReadFloat(_base + Offsets.dwSensitivity);
            if (v < 0.05f || v > 15f)
            {
                ulong p1 = ReadPtr(_base + Offsets.dwSensitivity);
                if (!ValidPtr(p1)) return;
                v = ReadFloat(p1 + Offsets.dwSensitivity_sensitivity);
                if (v < 0.05f || v > 15f)
                {
                    v = ReadFloat(p1);
                    if (v < 0.05f || v > 15f) return;
                }
            }
            Sensitivity = v;
        }

        // ------------------------------------------------------------------ update
        public static void Update()
        {
            if (!Attached) { if (!TryAttach()) { Status = "no process"; Drawn = 0; return; } }

            if (_base == 0)
            {
                _base = Native.ModuleBase(_pid, "client.dll");
                if (_base == 0) { Status = "no client.dll"; Drawn = 0; return; }
            }

            if (++_pidTick % 120 == 0 && !ProcessAlive())
            {
                Log.Line("process gone");
                Detach();
                Status = "no process";
                return;
            }

            ReadBuild();

            _list = ReadPtr(_base + Offsets.dwEntityList);
            ulong pawn = ReadPtr(_base + Offsets.dwLocalPlayerPawn);
            ulong ctrl = ReadPtr(_base + Offsets.dwLocalPlayerController);

            CheckWorld(_list, pawn, ctrl);

            LocalPawn = ValidPtr(pawn) ? pawn : 0;
            LocalController = ValidPtr(ctrl) ? ctrl : 0;

            if (LocalPawn == 0) { Status = "search"; Drawn = 0; _snap = new Track[0]; }

            int team = LocalPawn != 0 ? ReadByte(LocalPawn + Offsets.m_iTeamNum) : 0;
            LocalTeam = (team >= 2 && team <= 3) ? team : 0;

            if (LocalPawn != 0)
            {
                LocalHealth = ReadInt(LocalPawn + Offsets.m_iHealth);
                LocalLife = ReadByte(LocalPawn + Offsets.m_lifeState);
                LocalNode = ReadPtr(LocalPawn + Offsets.m_pGameSceneNode);

                if (ValidPtr(LocalNode))
                {
                    Vec3 o = ReadVec(LocalNode + Offsets.m_vecAbsOrigin);
                    if (Plausible(o)) LocalOrigin = o;
                }

                Vec3 vo = ReadVec(LocalPawn + Offsets.m_vecViewOffset);
                Vec3 eye = new Vec3(LocalOrigin.X + vo.X, LocalOrigin.Y + vo.Y, LocalOrigin.Z + vo.Z);
                if (PlausibleBone(LocalOrigin, eye)) Eye = eye;
            }

            ReadMatrix();
            ViewAngles = ReadAngles(_base + Offsets.dwViewAngles);
            ReadSensitivity();

            if (Build != 0 && Build != Offsets.BakedBuild && _buildWarned < 3)
            {
                _buildWarned++;
                Log.Line("build " + Build + " (baked " + Offsets.BakedBuild + ")");
            }

            // Calibration: adopt blind with no pawn, otherwise search on a throttle.
            if (!Calibrated)
            {
                if (LocalPawn == 0) Lock(_chunkOff, _stride, _entOff, -1);
                else if (++_discoverTick % DiscoverEvery == 0) DiscoverLayout();

                if (!Calibrated) { Status = "layout search"; Drawn = 0; return; }
            }

            SyncIndex();
            VerifyLayout();

            if (LocalPawn == 0) return;

            Status = LocalHealth > 0 && LocalLife == 0 ? "ok" : "dead";
            if (++_scanTick % ScanEvery == 0) Rescan();
        }

        // ------------------------------------------------------------------ info
        public static string ScanInfo
        {
            get
            {
                return string.Format("b{0} idx{1} cal {2} trk{3} w{4} sr{5} lay{6:X}/{7:X} rj{8}/{9}/{10}/{11}/{12}/{13} wk{14}",
                    Build, LocalIndex,
                    Calibrated ? "OK" : "FAIL",
                    Players.Count, Walked, ScanHits, _chunkOff, _stride,
                    RejTeam, RejHp, RejNode, RejOrigin, RejCtrl, RejRound, RejWeak);
            }
        }

        public static float DistanceTo(Vec3 v)
        {
            return (float)Math.Sqrt(
                Math.Pow(v.X - LocalOrigin.X, 2) +
                Math.Pow(v.Y - LocalOrigin.Y, 2) +
                Math.Pow(v.Z - LocalOrigin.Z, 2)) / UnitsPerMeter;
        }
    }
}