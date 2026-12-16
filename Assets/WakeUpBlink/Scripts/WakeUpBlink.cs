using UnityEngine;
using UnityEngine.Events;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace WakeUpEffect
{
    /// <summary>
    /// 醒來眨眼效果的時間軸：
    /// 1. 全黑 → 場景的輪廓線由近到遠、閃爍著浮現
    /// 2. 眼皮從上下闔上
    /// 3. 微微睜開一條縫（模糊）→ 眨一下 → 完全睜開，模糊慢慢退掉
    /// 畫面效果由 WakeUpBlinkFeature 負責；這個元件只決定每個時間點的數值。
    /// 使用：掛在場景任一物件上（預設進場自動播放），或在程式呼叫 WakeUpBlink.Play()。
    /// </summary>
    public sealed class WakeUpBlink : MonoBehaviour
    {
        [Tooltip("場景開始時自動播放")]
        public bool playOnStart = true;

        [Header("1. 黑畫面 + 線")]
        public float blackHold = 0.5f;
        public float edgeFadeIn = 1.6f;
        public float edgeHold = 0.9f;
        public Color edgeColor = Color.white;
        [Tooltip("線的粗細（像素）")]
        public float edgeThickness = 1.2f;
        [Tooltip("線從近到遠浮現：一開始只看得到這麼近（公尺），最後到 edgeMaxDistance")]
        public float edgeStartDistance = 6f;
        public float edgeMaxDistance = 70f;

        [Header("2. 闔眼")]
        public float lidClose = 0.35f;
        public float closedHold = 0.35f;

        [Header("3. 睜眼")]
        public float peekOpen = 0.45f;
        [Tooltip("第一次睜開的縫有多大（0~1）")]
        [Range(0f, 1f)] public float peekAmount = 0.35f;
        public float peekHold = 0.15f;
        public float blinkClose = 0.15f;
        public float finalOpen = 1.1f;
        [Tooltip("睜眼後模糊消退的時間")]
        public float blurRecover = 1.8f;
        [Tooltip("眼皮邊緣的柔和度")]
        [Range(0f, 0.5f)] public float lidSoftness = 0.12f;

        [Header("其他")]
        [Tooltip("聲音跟著醒來慢慢變大（改 AudioListener.volume，播完還原）")]
        public bool fadeInAudio = true;
        [Tooltip("開場 1 秒後按任意鍵 / 滑鼠左鍵，用 3 倍速播完")]
        public bool skippable = true;
        [Tooltip("完全睜開後多久算「播完」（HideUI 變 false、觸發 onFinished）")]
        public float uiDelay = 0.5f;
        [Tooltip("播完時呼叫（例如：打開 UI、開始遊戲計時）")]
        public UnityEvent onFinished = new UnityEvent();

        /// <summary>正在播放的那一個（沒有在播 = null）</summary>
        public static WakeUpBlink Current { get; private set; }
        /// <summary>UI 要不要先藏起來（播放中、還沒完全睜開時為 true）</summary>
        public static bool HideUI => Current && Current.hideUI;

        float t, speed = 1f, startVolume = 1f, startedAt;
        bool hideUI, warned, finished;
        enum Mode { Idle, WakeUp, ShortBlink }
        Mode mode;
        bool playing => mode != Mode.Idle;
        public bool IsShortBlink => mode == Mode.ShortBlink;
        System.Action closed, completed;
        bool reachedClosed;
        int startFrame;

        [Header("Short Blink Settings")]
        [Min(0.001f)] public float shortBlinkCloseDuration = 0.08f;
        [Min(0f)] public float shortBlinkClosedHold = 0.04f;
        [Min(0.001f)] public float shortBlinkOpenDuration = 0.13f;
        [Range(0f, 0.5f)] public float shortBlinkSoftness = 0.12f;
        [Range(0f, 1f)] public float shortBlinkBlur = 0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState()
        {
            Current = null;
            WakeUpBlinkState.active = false;
            WakeUpBlinkState.lidOpen = 1f;
            WakeUpBlinkState.blackout = WakeUpBlinkState.edgeBrightness = WakeUpBlinkState.blur = 0f;
            WakeUpBlinkState.lidSoftness = 0.12f;
            WakeUpBlinkState.seed = 0f;
            WakeUpBlinkState.lastRenderedAt = -1f;
        }

        public void PlayShortBlink(System.Action onFullyClosed, System.Action onCompleted = null)
        {
            if (!isActiveAndEnabled || Current || playing) return;
            Current = this;
            mode = Mode.ShortBlink;
            closed = onFullyClosed;
            completed = onCompleted;
            reachedClosed = false;
            startFrame = Time.frameCount;
            t = 0f;
            hideUI = false;
            WakeUpBlinkState.active = true;
            WakeUpBlinkState.blackout = WakeUpBlinkState.edgeBrightness = 0f;
            WakeUpBlinkState.lidOpen = 1f;
            WakeUpBlinkState.lidSoftness = shortBlinkSoftness;
            WakeUpBlinkState.blur = shortBlinkBlur;
        }

        void UpdateShortBlink()
        {
            if (Time.frameCount == startFrame) return;
            t += Time.unscaledDeltaTime;
            float close = Mathf.Max(0.001f, shortBlinkCloseDuration);
            float openAt = close + Mathf.Max(0f, shortBlinkClosedHold);
            float duration = Mathf.Max(0.001f, shortBlinkOpenDuration);
            // Ease can round to 1 just before close. Reserve zero for the callback frame.
            if (t < close && !reachedClosed)
                WakeUpBlinkState.lidOpen = Mathf.Max(0.00001f, 1f - Ease(t / close));
            else if (!reachedClosed)
            {
                // Even a long frame must submit a closed mask before reopening.
                reachedClosed = true;
                WakeUpBlinkState.lidOpen = 0f;
                var callback = closed;
                closed = null;
                callback?.Invoke();
                return;
            }
            else if (t < openAt + duration)
                WakeUpBlinkState.lidOpen = Ease((t - openAt) / duration);
            else
            {
                var callback = completed;
                Stop();
                callback?.Invoke();
            }
        }
        int frames, renderedFrames;

        /// <summary>從程式播放（場景裡已經有 WakeUpBlink 就用它的設定）</summary>
        public static WakeUpBlink Play()
        {
            WakeUpBlink b = FindFirstObjectByType<WakeUpBlink>();
            if (!b) b = new GameObject("[WakeUpBlink]").AddComponent<WakeUpBlink>();
            b.Begin();
            return b;
        }

        void Start()
        {
            if (playOnStart && !playing) Begin();
        }

        /// <summary>從頭開始播</summary>
        public void Begin()
        {
            if (Current) Current.Stop();
            Current = this;
            t = 0f; speed = 1f; frames = renderedFrames = 0;
            mode = Mode.WakeUp; hideUI = true; finished = false; warned = false;
            startedAt = Time.unscaledTime;
            startVolume = AudioListener.volume;
            Apply(); // 第一幀就是黑的
        }

        /// <summary>立刻結束（畫面恢復正常）</summary>
        public void Stop()
        {
            if (!playing) return;
            bool restoreAudio = mode == Mode.WakeUp && fadeInAudio;
            mode = Mode.Idle;
            closed = completed = null;
            reachedClosed = hideUI = false;
            if (Current != this) return;
            if (restoreAudio) AudioListener.volume = startVolume;
            ResetState();
        }

        void OnDisable() => Stop();

        void Update()
        {
            if (!playing) return;
            if (IsShortBlink) { UpdateShortBlink(); return; }
            // 剛進場景的前幾幀常卡頓（載入）：每幀最多前進 1/30 秒，開場才不會被跳掉一大段
            float dt = Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
            frames++;
            if (skippable && t > 1f && speed == 1f && AnyKeyDown()) speed = 3f;
            t += dt * speed;
            Apply();

            // Renderer 沒加 Feature：看不到效果，提醒一次
            if (WakeUpBlinkState.lastRenderedAt >= startedAt) renderedFrames++;
            if (!warned && frames > 30 && renderedFrames == 0 && WakeUpBlinkState.active)
            {
                warned = true;
                Debug.LogWarning("[WakeUpBlink] 看不到效果：請在 URP Renderer 的 Renderer Features 加上 WakeUpBlinkFeature（見 README）");
            }
        }

        static bool AnyKeyDown()
        {
#if ENABLE_INPUT_SYSTEM
            return (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame) ||
                   (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame);
#else
            return Input.anyKeyDown;
#endif
        }

        static float Ease(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

        void Apply()
        {
            // 各段的時間點
            float tEdge = blackHold;
            float tClose = tEdge + edgeFadeIn + edgeHold;
            float tClosed = tClose + lidClose;
            float tPeek = tClosed + closedHold;
            float tPeekEnd = tPeek + peekOpen;
            float tBlink = tPeekEnd + peekHold;
            float tOpen = tBlink + blinkClose;
            float tEnd = tOpen + finalOpen;
            float tDone = Mathf.Max(tEnd, tPeek + blurRecover);

            float blackout = t < tClosed ? 1f : 0f; // 闔眼的瞬間換回原畫面
            // 線：由近到遠、閃爍著浮現
            float e = Ease((t - tEdge) / Mathf.Max(0.01f, edgeFadeIn));
            float stutter = e < 1f && Mathf.PerlinNoise(t * 9f, 3.1f) < 0.3f * (1f - e) ? 0.35f : 1f;

            // 眼皮
            float lid;
            if (t < tClose) lid = 1f;
            else if (t < tClosed) lid = 1f - Ease((t - tClose) / Mathf.Max(0.01f, lidClose));
            else if (t < tPeek) lid = 0f;
            else if (t < tPeekEnd) lid = peekAmount * Ease((t - tPeek) / Mathf.Max(0.01f, peekOpen));
            else if (t < tBlink) lid = peekAmount;
            else if (t < tOpen) lid = peekAmount * (1f - Ease((t - tBlink) / Mathf.Max(0.01f, blinkClose))) + 0.03f;
            else lid = Mathf.Lerp(0.03f, 1f, Ease((t - tOpen) / Mathf.Max(0.01f, finalOpen)));

            float blur = t < tPeek ? 1f : 1f - Ease((t - tPeek) / Mathf.Max(0.01f, blurRecover));

            WakeUpBlinkState.active = t < tDone;
            WakeUpBlinkState.blackout = blackout;
            WakeUpBlinkState.edgeBrightness = e * stutter;
            WakeUpBlinkState.edgeColor = edgeColor;
            WakeUpBlinkState.edgeThickness = edgeThickness;
            WakeUpBlinkState.edgeMaxDistance = Mathf.Lerp(edgeStartDistance, edgeMaxDistance, e);
            WakeUpBlinkState.lidOpen = lid;
            WakeUpBlinkState.lidSoftness = lidSoftness;
            WakeUpBlinkState.blur = blur;
            WakeUpBlinkState.seed = Mathf.Floor(t * 12f);

            hideUI = t < tOpen + uiDelay;
            if (fadeInAudio)
            {
                float k = t < tPeek ? Mathf.Lerp(0.05f, 0.35f, Ease(t / tPeek))
                                    : Mathf.Lerp(0.35f, 1f, Ease((t - tPeek) / Mathf.Max(0.01f, tEnd - tPeek)));
                AudioListener.volume = startVolume * k;
            }

            if (t >= tDone && !hideUI && !finished)
            {
                finished = true;
                Stop();
                onFinished?.Invoke();
            }
        }
    }
}
