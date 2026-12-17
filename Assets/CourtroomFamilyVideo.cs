using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

[DisallowMultipleComponent]
public sealed class CourtroomFamilyVideo : MonoBehaviour
{
    [SerializeField] private VideoClip clip;
    [SerializeField, Range(0f, 1f)] private float volume = .8f;

    private VideoPlayer player;
    private RectTransform panel;
    private RawImage picture;
    private AspectRatioFitter aspect;
    private Action<bool> onFinished;
    private float prepareDeadline;

    public bool HasClip => clip != null;
    public bool IsPlaying => onFinished != null;

    public bool TryPlay(Canvas canvas, Action<bool> finished)
    {
        if (!HasClip || canvas == null || finished == null ||
            !isActiveAndEnabled || IsPlaying)
            return false;

        onFinished = finished;

        panel = MakeRect(canvas.transform, "Family Statement Video",
            new Vector2(.10f, .39f), new Vector2(.90f, .96f));

        var background = panel.gameObject.AddComponent<Image>();
        background.color = new Color32(16, 17, 21, 255);
        background.raycastTarget = false;

        RectTransform screen = MakeRect(panel, "Video Picture", Vector2.zero, Vector2.one);

        aspect = screen.gameObject.AddComponent<AspectRatioFitter>();
        aspect.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        aspect.aspectRatio = 16f / 9f;

        picture = screen.gameObject.AddComponent<RawImage>();
        picture.raycastTarget = false;
        picture.enabled = false;

        player = panel.gameObject.AddComponent<VideoPlayer>();
        player.playOnAwake = false;
        player.source = VideoSource.VideoClip;
        player.clip = clip;
        player.renderMode = VideoRenderMode.APIOnly;
        player.audioOutputMode = VideoAudioOutputMode.Direct;
        player.isLooping = false;
        player.prepareCompleted += PlayPrepared;
        player.loopPointReached += PlayEnded;
        player.errorReceived += PlayFailed;

        prepareDeadline = Time.realtimeSinceStartup + 12f;
        player.Prepare();
        return true;
    }

    public void Skip()
    {
        if (IsPlaying)
            Finish(true);
    }

    private void Update()
    {
        if (player == null)
            return;

        if (!player.isPrepared && Time.realtimeSinceStartup > prepareDeadline)
        {
            PlayFailed(player, "影片準備逾時。");
            return;
        }

        if (!picture.enabled && player.texture != null)
        {
            picture.texture = player.texture;
            picture.enabled = true;
        }
    }

    private void PlayPrepared(VideoPlayer source)
    {
        if (source.width > 0 && source.height > 0)
            aspect.aspectRatio = (float)source.width / source.height;

        if (source.audioTrackCount > 0)
            source.SetDirectAudioVolume(0, volume);

        source.Play();
    }

    private void PlayEnded(VideoPlayer source)
    {
        Finish(true);
    }

    private void PlayFailed(VideoPlayer source, string error)
    {
        Debug.LogWarning("庭審影片播放失敗：" + error, this);
        Finish(false);
    }

    private void OnDisable()
    {
        if (IsPlaying)
            Finish(false);
    }

    private void Finish(bool continueHearing)
    {
        Action<bool> finished = onFinished;
        onFinished = null;

        if (player != null)
        {
            player.prepareCompleted -= PlayPrepared;
            player.loopPointReached -= PlayEnded;
            player.errorReceived -= PlayFailed;
            player.Stop();
            player = null;
        }

        if (panel != null)
        {
            panel.gameObject.SetActive(false);
            Destroy(panel.gameObject);
            panel = null;
        }

        finished?.Invoke(continueHearing);
    }

    private static RectTransform MakeRect(
        Transform parent, string name, Vector2 min, Vector2 max)
    {
        var rect = new GameObject(name, typeof(RectTransform))
            .GetComponent<RectTransform>();

        rect.SetParent(parent, false);
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return rect;
    }
}