namespace PGRDesktop.App
{
    internal static class IdleImageSize
    {
        internal static bool TryRead(byte[] bytes, out int width, out int height)
        {
            width = height = 0;
            if (bytes == null || bytes.Length < 24) return false;
            if (bytes[0] == 137 && bytes[1] == 80 && bytes[2] == 78 && bytes[3] == 71 &&
                bytes[12] == 'I' && bytes[13] == 'H' && bytes[14] == 'D' && bytes[15] == 'R')
            {
                width = Word(bytes, 16) << 16 | Word(bytes, 18);
                height = Word(bytes, 20) << 16 | Word(bytes, 22);
                return width > 0 && height > 0;
            }
            if (bytes[0] != 0xff || bytes[1] != 0xd8) return false;
            for (var i = 2; i + 3 < bytes.Length;)
            {
                if (bytes[i++] != 0xff) return false;
                while (i < bytes.Length && bytes[i] == 0xff) i++;
                if (i + 2 >= bytes.Length) return false;
                var marker = bytes[i++];
                if (marker == 0xda || marker == 0xd9) return false;
                var length = Word(bytes, i);
                if (length < 2 || length > bytes.Length - i) return false;
                if (marker >= 0xc0 && marker <= 0xcf && marker != 0xc4 && marker != 0xc8 && marker != 0xcc)
                {
                    if (length < 8) return false;
                    height = Word(bytes, i + 3);
                    width = Word(bytes, i + 5);
                    return width > 0 && height > 0;
                }
                i += length;
            }
            return false;
        }

        private static int Word(byte[] data, int start) => data[start] << 8 | data[start + 1];
    }
}
