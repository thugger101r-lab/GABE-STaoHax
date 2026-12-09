namespace GabeTaoHax
{
    internal static class Bones
    {
        public const int Pelvis = 0;
        public const int Spine0 = 1;
        public const int Spine1 = 2;
        public const int Spine2 = 3;
        public const int Chest = 3;
        public const int Neck = 4;
        public const int HeadAlt = 5;
        public const int Head = 6;

        public const int Count = 8;
        public const int Stride = 32;
        public const ulong BoneArray = 0x80;

        public static int FromName(string name)
        {
            if (string.IsNullOrEmpty(name)) return Spine1;
            switch (name.Trim().ToLowerInvariant())
            {
                case "head": return Head;
                case "neck": return Neck;
                case "chest": return Chest;
                case "stomach":
                case "spine": return Spine1;
                case "pelvis":
                case "feet": return Pelvis;
                default: return Spine1;
            }
        }
    }
}