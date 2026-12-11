using System;
using System.Collections.Generic;
using DecodedSprite = CK.DynamicAtlas.Runtime.AtlasDataLoader.DecodedSprite;

namespace CK.DynamicAtlas.Runtime
{
    public partial class AtlasManager
    {
        private readonly List<DecodedSprite> _uploads = new List<DecodedSprite>();
        private int _maxUploadsPerFrame;

        /// <summary>Shared by both streamers on this manager. Zero keeps immediate uploads.</summary>
        public int MaxUploadsPerFrame
        {
            get => _maxUploadsPerFrame;
            set => _maxUploadsPerFrame = value >= 0 ? value : throw new ArgumentOutOfRangeException(nameof(value));
        }

        public int PendingUploadCount => _uploads.Count;

        /// <summary>Promote a requested region among decoded results without changing IO or pack order.</summary>
        public bool PrioritizeUpload(string atlasName, string spriteName)
        {
            if (!_database.TryGetRecord(new AtlasKey(atlasName, spriteName), out var record) ||
                record.State != RegionLoadState.Loading) return false;
            record.UploadFirst = true;
            return true;
        }

        private void AcceptDecodedSprite(DecodedSprite sprite)
        {
            var task = sprite.Context.Task;
            if (_isDestroyed || task.IsCancelled || task.IsFailed)
            {
                if (sprite.Data.IsCreated) sprite.Data.Dispose();
                return;
            }

            // Errors must reach the normal failure path even if the upload queue is full.
            if (!sprite.Data.IsCreated || (MaxUploadsPerFrame == 0 && _uploads.Count == 0))
                _dataLoader.Upload(sprite);
            else
                _uploads.Add(sprite);
        }

        // Both streamer Updates have completed. Remove before invoking callbacks: a callback
        // can unload a region, queue another request or clear the manager synchronously.
        private void LateUpdate()
        {
            int budget = MaxUploadsPerFrame == 0 ? int.MaxValue : MaxUploadsPerFrame;
            while (_uploads.Count != 0 && budget > 0)
            {
                int index = _uploads.FindIndex(item => item.Context.Record.UploadFirst);
                if (index < 0) index = 0;
                var sprite = _uploads[index];
                _uploads.RemoveAt(index);
                if (sprite.Context.Task.IsCancelled || sprite.Context.Task.IsFailed)
                {
                    sprite.Data.Dispose();
                    continue;
                }
                --budget;
                _dataLoader.Upload(sprite);
            }
        }

        private void DiscardPendingUpload(AssemblyTask task)
        {
            for (int i = 0; i < _uploads.Count; ++i)
            {
                if (_uploads[i].Context.Task != task) continue;
                var sprite = _uploads[i];
                _uploads.RemoveAt(i);
                sprite.Data.Dispose();
                return;
            }
        }

        private void DiscardPendingUploads()
        {
            foreach (var sprite in _uploads) sprite.Data.Dispose();
            _uploads.Clear();
        }
    }
}
