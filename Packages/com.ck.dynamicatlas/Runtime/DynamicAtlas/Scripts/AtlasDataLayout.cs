using System;
using System.IO;
using K4os.Compression.LZ4;
using UnityEngine;

namespace CK.DynamicAtlas.Runtime
{
    /// <summary>
    /// 图集数据集固定目录布局约定（Editor 生成端与 Runtime 加载端共享）。
    /// 固定覆盖方案：每个数据集目录直接持有 AtlasManifest.txt 与 &lt;atlas&gt;.txt/.sasdata，
    /// 无版本指针/历史目录。
    /// </summary>
    public static class AtlasDataLayout
    {
        /// <summary>
        /// 未完成标记文件名：覆盖开始即写入数据集目录，全部产物与索引成功提交后才删除。
        /// 加载入口、自检与构建入口检测到该标记即拒绝使用数据并提示重新生成。
        /// 该标记只表示本次输出是否完整，不承载版本 ID、历史或回滚。
        /// </summary>
        public const string IncompleteMarkerFileName = ".incomplete";

        internal const int BlockSize = 4;
        internal const int BytesPerBlock = 16;

        internal static bool IsSupportedAtlasSize(int side)
        {
            return side >= BlockSize && (side & (side - 1)) == 0 &&
                   (long)side * side <= int.MaxValue;
        }

        internal static bool TryGetPaddedDimensions(int width, int height, int padding, int atlasSize,
            out int paddedWidth, out int paddedHeight)
        {
            paddedWidth = paddedHeight = 0;
            long w = width + 2L * padding;
            long h = height + 2L * padding;
            if (width <= 0 || height <= 0 || padding < 0 || padding % BlockSize != 0 ||
                !IsSupportedAtlasSize(atlasSize) || w > atlasSize || h > atlasSize)
                return false;

            paddedWidth = (int)w;
            paddedHeight = (int)h;
            return true;
        }

        internal static int Blocks(int pixels) => (pixels + BlockSize - 1) / BlockSize;

        internal static int SpriteBytes(int paddedWidth, int paddedHeight) =>
            Blocks(paddedWidth) * Blocks(paddedHeight) * BytesPerBlock;

        internal static void ValidateReadRange(int offset, int length, long sourceLength, string path)
        {
            if (offset < 0 || length <= 0 || (long)offset + length > sourceLength)
                throw new InvalidDataException($"Out-of-range read for {path}: offset {offset}, length {length}, source length {sourceLength}");
        }

        internal static int GetContainerSize(AsyncPaddedStreamer.IORequest request, int minContainerSize,
            int atlasSize)
        {
            if (!TryGetPaddedDimensions(request.Width, request.Height, 0, atlasSize, out _, out _) ||
                !IsSupportedAtlasSize(minContainerSize) || minContainerSize > atlasSize)
                throw new InvalidDataException($"Invalid atlas dimensions for {request.FilePath}: {request.Width}x{request.Height}");

            return Math.Max(minContainerSize, Mathf.NextPowerOfTwo(Math.Max(request.Width, request.Height)));
        }

        internal static bool IsValidPayloadLength(int length, int spriteBytes, bool useLz4)
        {
            return length > 0 && (useLz4 ? length <= LZ4Codec.MaximumOutputSize(spriteBytes) : length == spriteBytes);
        }

        internal static void ValidatePayloadLength(AsyncPaddedStreamer.IORequest request, bool useLz4)
        {
            int expected = SpriteBytes(request.Width, request.Height);
            if (!IsValidPayloadLength(request.CompressedSize, expected, useLz4))
                throw new InvalidDataException($"Invalid payload length for {request.FilePath}: {request.CompressedSize}, decoded size {expected}");
        }
    }
}
