using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using R3;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.U2D;
using VContainer.Unity;

namespace ElementalBlacksmithStory.Core
{
    public abstract class BaseSpriteLoader : IAsyncStartable, IDisposable
    {
        protected virtual string AtlasAddress => null;
        protected virtual string[] AtlasAddresses => !string.IsNullOrEmpty(AtlasAddress) ? new[] { AtlasAddress } : Array.Empty<string>();
        private const int PRELOAD_YIELD_BATCH = 32;
        private readonly List<SpriteAtlas> _cachedAtlases = new();
        private readonly List<AsyncOperationHandle<SpriteAtlas>> _atlasHandlers = new();
        private readonly Dictionary<uint, Sprite> _cachedSprites = new();
        private readonly CompositeDisposable _disposable = new();
        private CancellationTokenSource _cts = new();
        private UniTaskCompletionSource<bool> _tcs = new();
        private bool _isDisposed;
        protected readonly Sprite DefaultSprite;

        protected BaseSpriteLoader(Sprite defaultSprite = null)
        {
            DefaultSprite = defaultSprite;
        }
        /// <summary>
        /// 스프라이트 아틀라스를 비동기적으로 로드
        /// </summary>
        /// <param name="cancellation"></param>
        /// <returns></returns>
        public async UniTask StartAsync(CancellationToken cancellation = default)
        {
            try
            {
                var addresses = AtlasAddresses;
                for (int i = 0; i < addresses.Length; i++)
                {
                    var handle = Addressables.LoadAssetAsync<SpriteAtlas>(addresses[i]);
                    _atlasHandlers.Add(handle);
                    var atlas = await handle.ToUniTask(cancellationToken: cancellation);
                    if (atlas != null) _cachedAtlases.Add(atlas);
                }
                _tcs.TrySetResult(true);
                PreloadAllSpritesAsync(cancellation).Forget();
            }
            catch (Exception e)
            {
                _tcs.TrySetException(e);
                Debug.LogError($"[SpriteLoader] 아틀라스 로드 실패: {e}");
            }
        }
        /// <summary>
        /// 메모리 캐시에 이미 로드된 스프라이트를 동기 조회
        /// </summary>
        public bool TryGetCachedSprite(uint id, out Sprite sprite)
        {
            return _cachedSprites.TryGetValue(id, out sprite) && sprite != null;
        }

        /// <summary>
        /// id를 사용하여 비동기적으로 스프라이트를 로드, 캐시에 있으면 즉시 반환
        /// </summary>
        /// <param name="id"></param>
        /// <param name="ct"></param>
        /// <returns></returns>
        public async UniTask<Sprite> GetSprite(uint id, CancellationToken ct = default)
        {
            if (_cachedSprites.TryGetValue(id, out Sprite cached) && cached != null)
            {
                return cached;
            }

            if (_cachedAtlases.Count == 0) await _tcs.Task.AttachExternalCancellation(ct);

            if (_cachedSprites.TryGetValue(id, out cached) && cached != null)
            {
                return cached;
            }

            if (_cachedAtlases.Count == 0) return DefaultSprite;

            string idStr = id.ToString();
            for (int i = 0; i < _cachedAtlases.Count; i++)
            {
                var sprite = _cachedAtlases[i].GetSprite(idStr);
                if (sprite != null)
                {
                    _cachedSprites[id] = sprite;
                    return sprite;
                }
            }
            Debug.LogWarning($"[SpriteLoader] {id}를 찾을 수 없음");
            return DefaultSprite;
        }

        private async UniTaskVoid PreloadAllSpritesAsync(CancellationToken cancellation)
        {
            if (_isDisposed) return;

            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellation, _cts.Token);
            CancellationToken ct = linkedCts.Token;

            int processed = 0;
            for (int i = 0; i < _cachedAtlases.Count; i++)
            {
                if (ct.IsCancellationRequested || _isDisposed) return;

                SpriteAtlas atlas = _cachedAtlases[i];
                if (atlas == null) continue;

                int count = atlas.spriteCount;
                if (count <= 0) continue;

                Sprite[] buffer = new Sprite[count];
                int filled = atlas.GetSprites(buffer);

                for (int j = 0; j < filled; j++)
                {
                    Sprite sprite = buffer[j];
                    if (sprite == null) continue;

                    if (ct.IsCancellationRequested || _isDisposed)
                    {
                        UnityEngine.Object.Destroy(sprite);
                        continue;
                    }

                    if (!TryParseSpriteId(sprite.name, out uint id) || _cachedSprites.ContainsKey(id))
                    {
                        // 이미 On-Demand로 캐싱됐거나 숫자 ID가 아닌 중복 클론은 즉시 해제
                        UnityEngine.Object.Destroy(sprite);
                    }
                    else
                    {
                        _cachedSprites.Add(id, sprite);
                    }

                    processed++;
                    if (processed >= PRELOAD_YIELD_BATCH)
                    {
                        processed = 0;
                        bool canceled = await UniTask.Yield(PlayerLoopTiming.Update, ct).SuppressCancellationThrow();
                        if (canceled || _isDisposed)
                        {
                            // 남은 미처리 클론 해제
                            for (int k = j + 1; k < filled; k++)
                            {
                                if (buffer[k] != null) UnityEngine.Object.Destroy(buffer[k]);
                            }
                            return;
                        }
                    }
                }
            }
        }

        private static bool TryParseSpriteId(string spriteName, out uint id)
        {
            id = 0u;
            if (string.IsNullOrEmpty(spriteName)) return false;

            int length = spriteName.Length;
            if (length > 7 && spriteName.EndsWith("(Clone)", StringComparison.Ordinal))
            {
                length -= 7;
            }

            if (length <= 0) return false;

            uint value = 0u;
            for (int i = 0; i < length; i++)
            {
                char c = spriteName[i];
                if (c < '0' || c > '9') return false;

                uint digit = (uint)(c - '0');
                if (value > (uint.MaxValue - digit) / 10u) return false;
                value = value * 10u + digit;
            }

            id = value;
            return true;
        }

        public void Dispose()
        {
            if (_isDisposed) return;
            _isDisposed = true;

            _cts.Cancel();
            _cts.Dispose();

            foreach (var pair in _cachedSprites)
            {
                if (pair.Value != null)
                {
                    UnityEngine.Object.Destroy(pair.Value);
                }
            }
            _cachedSprites.Clear();

            for (int i = 0; i < _atlasHandlers.Count; i++)
            {
                var handle = _atlasHandlers[i];
                if (handle.IsValid())
                    Addressables.Release(handle);
            }
            _atlasHandlers.Clear();
            _cachedAtlases.Clear();
            _disposable.Dispose();
        }
    }
}