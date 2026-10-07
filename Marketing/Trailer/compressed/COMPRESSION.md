# Compressed trailers

Encoded from the 10-bit masters and checked against them with VMAF (0-100; 95+ is visually indistinguishable on a phone). Every file was re-encoded at a lower CRF until it scored 97 or more.

- **H264** plays everywhere: ad networks, social uploads, older devices. It uses x264 veryslow with film tuning.
- **HEVC** is 10-bit and much smaller, for modern phones and players. It uses x265 slow.

| File | Codec | CRF | Size | vs master | VMAF mean | VMAF min |
|---|---|---|---|---|---|---|
| FruitBlast_Trailer_60s_1080x1920_H264.mp4 | H264 | 14 | 81.7 MB | 24% | 97.20 | 93.17 |
| FruitBlast_Trailer_60s_1080x1920_HEVC.mp4 | HEVC | 18 | 42.4 MB | 12% | 97.46 | 91.99 |
| FruitBlast_Trailer_60s_16x9_1920x1080_H264.mp4 | H264 | 12 | 126.3 MB | 39% | 97.20 | 93.60 |
| FruitBlast_Trailer_60s_16x9_1920x1080_HEVC.mp4 | HEVC | 18 | 38.6 MB | 12% | 97.08 | 92.11 |
