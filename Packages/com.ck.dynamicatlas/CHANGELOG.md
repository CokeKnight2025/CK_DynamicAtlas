# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.0.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [0.1.0] - 2026-07-29

### Added
- Initial open-source release
- Runtime dynamic texture atlas with zero-GC streaming
- Dual pluggable bin-packer backends (Guillotiere / RectGrid) with Burst SIMD optimization
- Two-phase commit repack transactions with CommandBuffer GPU submission
- LZ4 compression with block-padded binary format (.sasdata)
- Multi-platform streaming (Standalone/Android/iOS, Android native AAssetManager)
- Resident bytes streamer with single-flight cache and LRU eviction
- Configurable via ScriptableObject (DynamicAtlasConfig)
- Static facade (DynamicAtlas.Instance) for quick integration
- EditMode tests (Packer/manifest/AtlasTypes, 55 cases) and PlayMode tests (AtlasManager lifecycle, 10 cases)
- Samples: benchmark scenes, comparison with traditional SpriteAtlas, debug canvas
