using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;

[DefaultExecutionOrder(490)]
[DisallowMultipleComponent]
public sealed class CourtroomAudio : MonoBehaviour
{
    [Serializable]
    private sealed class Recording
    {
        [TextArea] public string subtitle;
        public AudioClip clip;
    }

    [SerializeField, Range(0f, 1f)] private float footstepVolume = .45f;
    [SerializeField, Range(0f, 1f)] private float musicVolume = .20f;
    [SerializeField, Range(0f, 1f)] private float dialogueVolume = .86f;
    [SerializeField] private AudioClip backgroundMusic;
    [SerializeField] private AudioClip[] hardSteps;
    [SerializeField] private AudioClip[] carpetSteps;
    [SerializeField] private Recording[] recordings;

    private const int StepRate = 24000;
    private const string Quiet = "肅靜！";

    private readonly List<AudioClip> generated = new List<AudioClip>();
    private readonly Dictionary<string, AudioClip> library = new Dictionary<string, AudioClip>();
    private readonly Dictionary<string, AudioClip> synthesized = new Dictionary<string, AudioClip>();
    private readonly ConcurrentQueue<string> replies = new ConcurrentQueue<string>();

    private AudioSource speech, music, shoe, orderVoice;
    private AudioListener listener;
    private Transform trial, orderProps;
    private TMP_Text role, subtitle;
    private CharacterController walker;
    private AudioClip[] hardFallback, softFallback;
    private Vector3 lastPosition;
    private float stride, nextFoyerSearch, deadline, pendingSince;
    private bool inFoyer, previousFoyer, voiceWarning, requestedChinese;
    private string lastCue, requested, pending;
    private int requestedRate, serial;

#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
    private System.Diagnostics.Process tts;
#endif

    private void Start()
    {
        if (recordings != null)
        {
            foreach (Recording item in recordings)
            {
                if (item != null && item.clip != null &&
                    !string.IsNullOrWhiteSpace(item.subtitle))
                {
                    library[item.subtitle.Trim()] = item.clip;
                }
            }
        }

        shoe = Source("Footsteps");
        speech = Source("Spoken Dialogue");
        music = Source("Court Score");
        music.loop = true;
        music.volume = 0f;
        music.clip = backgroundMusic != null ? backgroundMusic : MakeMusic();
        music.Play();

        hardFallback = new[] { MakeStep(false, 31), MakeStep(false, 71) };
        softFallback = new[] { MakeStep(true, 23), MakeStep(true, 89) };
        StartVoiceWorker();
        SendVoice(Quiet, 0, true);
    }

    private void LateUpdate()
    {
        if (music == null) return;

        if (trial == null)
        {
            trial = transform.Find("Trial UI");
            if (trial != null)
            {
                role = trial.Find("Dialogue Panel/Speaker")?.GetComponent<TMP_Text>();
                subtitle = trial.Find("Dialogue Panel/Dialogue")?.GetComponent<TMP_Text>();
            }
        }

        EnsureListener();
        UpdateFootsteps();

        bool video = IsVisible("News Clip") || IsVisible("Family Statement Video");
        bool audible = trial != null && trial.gameObject.activeInHierarchy &&
            !video && !IsVisible("Case Review Window");

        if (audible && subtitle != null && role != null)
        {
            Transform aside = trial.Find("Defense Aside");
            TMP_Text whisper = aside != null && aside.gameObject.activeInHierarchy
                ? aside.Find("Text")?.GetComponent<TMP_Text>()
                : null;

            if (whisper != null)
            {
                string text = whisper.text ?? "";
                int newline = text.IndexOf('\n');
                ReadDialogue("辯護律師", newline >= 0 ? text.Substring(newline + 1) : text);
            }
            else
            {
                ReadDialogue(role.text, subtitle.text);
            }
        }
        else if (lastCue != null)
        {
            lastCue = null;
            requested = null;
            speech.Stop();
        }

        PollVoice();

        bool talking = speech.isPlaying || requested != null || RecordedPerformancePlaying();
        float targetVolume = video || inFoyer ? 0f : musicVolume * (talking ? .28f : 1f);
        music.volume = Mathf.MoveTowards(music.volume, targetVolume, Time.unscaledDeltaTime * .8f);
    }

    private void ReadDialogue(string speaker, string lines)
    {
        string line = (lines ?? "").Trim();
        speaker = (speaker ?? "").Trim();
        string cue = speaker + "\n" + line;
        if (cue == lastCue) return;

        lastCue = cue;
        requested = null;
        speech.Stop();

        if (line.Length < 2 || line == "……" || string.IsNullOrEmpty(speaker) ||
            speaker == "旁聽席" || speaker == "陪審席" ||
            speaker == "Public Gallery" || speaker == "Jury Box" ||
            RecordedPerformancePlaying())
        {
            return;
        }

        requestedChinese = HasChinese(line);
        requestedRate = 1;

        if (speaker == "被害人家屬" || speaker == "Victim's Family")
            requestedRate = 2;
        else if (speaker == "審判長" || speaker == "Presiding Judge")
            requestedRate = 0;

        deadline = IsOrderShot()
            ? Time.unscaledTime + CutsceneWindow(speaker, line)
            : float.PositiveInfinity;

        if (library.TryGetValue(line, out AudioClip clip) ||
            synthesized.TryGetValue(VoiceKey(line, requestedRate), out clip))
        {
            PlayVoice(clip);
        }
        else
        {
            requested = line;
        }
    }

    private bool RecordedPerformancePlaying()
    {
        if (orderProps == null)
        {
            orderProps = transform.Find("Judge Gavel Props");
            if (orderProps != null)
                orderVoice = orderProps.GetComponent<AudioSource>();
        }

        if (IsOrderShot())
            return orderVoice != null && orderVoice.isPlaying;

        foreach (AudioSource source in GetComponents<AudioSource>())
        {
            if (!source.loop && source.isPlaying)
                return true;
        }

        return false;
    }

    private bool IsOrderShot()
    {
        Transform shot = transform.Find("Court Order Shot");
        return shot != null && shot.TryGetComponent(out Camera camera) && camera.enabled;
    }

    private static float CutsceneWindow(string speaker, string line)
    {
        if (line == Quiet || line == "Order!") return .78f;
        if (speaker == "被害人" || speaker == "Victim") return 3.10f;
        return 3.35f;
    }

    private void PlayVoice(AudioClip clip)
    {
        float remaining = deadline - Time.unscaledTime;
        if (remaining <= .08f || clip == null) return;

        speech.clip = clip;
        speech.pitch = Mathf.Clamp(clip.length / remaining, 1f, 1.65f);
        speech.volume = dialogueVolume;
        speech.Play();
    }

    private void UpdateFootsteps()
    {
        if (Time.unscaledTime >= nextFoyerSearch)
        {
            GameObject foyer = trial != null && !trial.gameObject.activeSelf
                ? GameObject.Find("Departure · Night Foyer/Epilogue Player")
                : null;

            inFoyer = foyer != null;
            if (walker == null || inFoyer != previousFoyer)
            {
                Transform body = inFoyer ? foyer.transform : transform.Find("Defendant Player");
                walker = body != null ? body.GetComponent<CharacterController>() : null;

                if (walker != null)
                    lastPosition = walker.transform.position;

                stride = 0f;
            }

            previousFoyer = inFoyer;
            nextFoyerSearch = Time.unscaledTime + .2f;
        }

        if (walker == null) return;

        Vector3 position = walker.transform.position;
        Vector3 moved = position - lastPosition;
        lastPosition = position;
        moved.y = 0f;

        if (!walker.enabled || !walker.isGrounded || moved.sqrMagnitude > .8f)
        {
            stride = 0f;
            return;
        }

        if (moved.sqrMagnitude < .000001f) return;
        stride += moved.magnitude;
        if (stride < .68f) return;
        stride -= .68f;

        bool carpet = Physics.Raycast(
            position + Vector3.up * .24f, Vector3.down, out RaycastHit hit,
            .65f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            && (hit.collider.name == "Carpet" || hit.collider.name == "Entry Mat");

        AudioClip[] choices = carpet ? carpetSteps : hardSteps;
        AudioClip[] defaults = carpet ? softFallback : hardFallback;

        AudioClip clip = choices != null && choices.Length > 0
            ? choices[UnityEngine.Random.Range(0, choices.Length)]
            : null;

        if (clip == null)
            clip = defaults[UnityEngine.Random.Range(0, defaults.Length)];

        shoe.pitch = UnityEngine.Random.Range(.94f, 1.06f);
        shoe.PlayOneShot(clip, footstepVolume * (carpet ? .68f : 1f));
    }

    private void EnsureListener()
    {
        if (listener != null && listener.isActiveAndEnabled) return;

        foreach (AudioListener item in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
        {
            if (!item.isActiveAndEnabled) continue;
            listener = item;
            return;
        }

        listener = music.gameObject.AddComponent<AudioListener>();
    }

    private bool IsVisible(string name)
    {
        Transform item = trial != null ? trial.Find(name) : null;
        return item != null && item.gameObject.activeInHierarchy;
    }

    private AudioSource Source(string name)
    {
        var child = new GameObject(name);
        child.transform.SetParent(transform, false);
        AudioSource source = child.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        return source;
    }

    private AudioClip MakeStep(bool soft, int seed)
    {
        var random = new System.Random(seed);
        var samples = new float[StepRate / 5];
        float low = 0f;

        for (int i = 0; i < samples.Length; i++)
        {
            float t = (float)i / StepRate;
            float noise = (float)(random.NextDouble() * 2 - 1);
            low = Mathf.Lerp(low, noise, soft ? .042f : .22f);

            float heel = Mathf.Exp(-32f * t)
                * Mathf.Sin(2f * Mathf.PI * (soft ? 80f : 112f) * t);
            float toe = Mathf.Exp(-Mathf.Pow((t - .054f) / .018f, 2f));
            float edge = Mathf.Clamp01(i / 32f)
                * Mathf.Clamp01((samples.Length - i) / 480f);

            samples[i] = edge *
                (.40f * heel + .55f * low * Mathf.Exp(-28f * t) + .12f * toe * low);
        }

        return SaveClip("Court Footstep", samples, StepRate);
    }

    private AudioClip MakeMusic()
    {
        const int rate = 22050;
        const float beat = .86f;

        var samples = new float[Mathf.RoundToInt(rate * beat * 16f)];
        int[,] notes =
        {
            { 45, 57, 64, 59 },
            { 41, 57, 60, 64 },
            { 48, 55, 60, 62 },
            { 43, 55, 59, 62 }
        };

        for (int bar = 0; bar < 4; bar++)
        {
            for (int n = 0; n < 4; n++)
            {
                float frequency = 440f * Mathf.Pow(2f, (notes[bar, n] - 69f) / 12f);
                int start = Mathf.RoundToInt((bar * 4 + n) * beat * rate);
                int length = Mathf.RoundToInt(rate * (n == 0 ? 3.0f : 1.6f));
                float gain = n == 0 ? .11f : .065f;

                for (int i = 0; i < length; i++)
                {
                    float t = (float)i / rate;
                    float wave = 2f * Mathf.PI * frequency * t;
                    float envelope = Mathf.Clamp01(t / .045f) * Mathf.Exp(-2.6f * t)
                        * Mathf.Clamp01((length - i) / 1600f);

                    samples[(start + i) % samples.Length] += gain * envelope
                        * (Mathf.Sin(wave) + .16f * Mathf.Sin(wave * 2f));
                }
            }
        }

        return SaveClip("Courtroom Instrumental", samples, rate);
    }

    private AudioClip SaveClip(string name, float[] samples, int rate)
    {
        AudioClip clip = AudioClip.Create(name, samples.Length, 1, rate, false);
        clip.SetData(samples, 0);
        generated.Add(clip);
        return clip;
    }

    private static bool HasChinese(string text)
    {
        foreach (char c in text)
            if (c >= '\u3400' && c <= '\u9fff') return true;

        return false;
    }

    private static string VoiceKey(string line, int rate) => rate + "|" + line;

    private void StartVoiceWorker()
    {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        const string script = @"
Add-Type -AssemblyName System.Speech
$engine = New-Object System.Speech.Synthesis.SpeechSynthesizer
$voices = @($engine.GetInstalledVoices() | Where-Object Enabled)
while ($null -ne ($line = [Console]::ReadLine())) {
    $parts = $line -split '\|',4
    if ($parts.Count -ne 4) { continue }
    $lang = $parts[1]
    $stream = $null
    try {
        $voice = $voices | Where-Object { $_.VoiceInfo.Culture.Name -eq $lang } | Select-Object -First 1
        if (!$voice) {
            $short = $lang.Substring(0,2)
            $voice = $voices | Where-Object { $_.VoiceInfo.Culture.TwoLetterISOLanguageName -eq $short } | Select-Object -First 1
        }
        if (!$voice) { throw 'No voice' }
        $engine.SelectVoice($voice.VoiceInfo.Name)
        $engine.Rate = [int]$parts[2]
        $text = [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($parts[3]))
        $stream = New-Object IO.MemoryStream
        $engine.SetOutputToWaveStream($stream)
        $engine.Speak($text)
        $engine.SetOutputToNull()
        [Console]::WriteLine($parts[0] + '|' + [Convert]::ToBase64String($stream.ToArray()))
    } catch {
        [Console]::WriteLine($parts[0] + '|error')
    } finally {
        if ($null -ne $stream) { $stream.Dispose() }
    }
}
$engine.Dispose()
";

        try
        {
            string executable = System.IO.Path.Combine(
                Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");

            tts = new System.Diagnostics.Process();
            tts.StartInfo = new System.Diagnostics.ProcessStartInfo
            {
                FileName = executable,
                Arguments = "-NoLogo -NoProfile -NonInteractive -EncodedCommand " +
                    Convert.ToBase64String(Encoding.Unicode.GetBytes(script)),
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            tts.OutputDataReceived += (_, ev) =>
            {
                if (ev.Data != null) replies.Enqueue(ev.Data);
            };

            tts.ErrorDataReceived += (_, __) => { };
            tts.Start();
            tts.BeginOutputReadLine();
            tts.BeginErrorReadLine();
        }
        catch (Exception)
        {
            StopVoiceWorker();
            WarnVoice();
        }
#endif
    }

    private void PollVoice()
    {
        while (replies.TryDequeue(out string reply))
        {
            int split = reply.IndexOf('|');
            if (split < 1 || !int.TryParse(reply.Substring(0, split), out int id) ||
                id != serial || pending == null)
                continue;

            string key = pending;
            pending = null;
            AudioClip clip = DecodeVoice(reply.Substring(split + 1));
            bool isCurrent = requested != null && VoiceKey(requested, requestedRate) == key;

            if (clip == null)
            {
                WarnVoice();
                if (isCurrent) requested = null;
            }
            else
            {
                synthesized[key] = clip;
                if (isCurrent)
                {
                    requested = null;
                    PlayVoice(clip);
                }
            }
        }

        if (pending != null)
        {
            if (Time.unscaledTime - pendingSince < 9f) return;
            pending = null;
            StopVoiceWorker();
        }

        if (requested == null) return;
        if (Time.unscaledTime >= deadline)
        {
            requested = null;
            return;
        }

        if (SendVoice(requested, requestedRate, requestedChinese)) return;
        WarnVoice();
        requested = null;
    }

    private bool SendVoice(string line, int rate, bool chinese)
    {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        try
        {
            if (tts != null && !tts.HasExited)
            {
                string language = chinese ? "zh-TW" : "en-US";
                string data = Convert.ToBase64String(Encoding.UTF8.GetBytes(line));

                serial++;
                tts.StandardInput.WriteLine(serial + "|" + language + "|" + rate + "|" + data);
                tts.StandardInput.Flush();

                pending = VoiceKey(line, rate);
                pendingSince = Time.unscaledTime;
                return true;
            }
        }
        catch (Exception)
        {
            StopVoiceWorker();
        }
#endif
        return false;
    }

    private AudioClip DecodeVoice(string data)
    {
        if (data == "error") return null;

        byte[] bytes;
        try
        {
            bytes = Convert.FromBase64String(data);
        }
        catch (FormatException)
        {
            return null;
        }

        if (bytes.Length < 44 || Encoding.ASCII.GetString(bytes, 0, 4) != "RIFF" ||
            Encoding.ASCII.GetString(bytes, 8, 4) != "WAVE")
            return null;

        int rate = 0, channels = 0, bits = 0;

        for (int p = 12; p <= bytes.Length - 8;)
        {
            string kind = Encoding.ASCII.GetString(bytes, p, 4);
            int size = BitConverter.ToInt32(bytes, p + 4);
            p += 8;
            if (size < 0 || size > bytes.Length - p) return null;

            if (kind == "fmt " && size >= 16)
            {
                if (BitConverter.ToInt16(bytes, p) != 1) return null;

                channels = BitConverter.ToInt16(bytes, p + 2);
                rate = BitConverter.ToInt32(bytes, p + 4);
                bits = BitConverter.ToInt16(bytes, p + 14);
            }
            else if (kind == "data" && rate > 0 && channels > 0 && bits == 16)
            {
                int frames = size / (channels * 2);
                if (frames == 0) return null;

                var samples = new float[frames];

                for (int i = 0; i < frames; i++)
                {
                    float sum = 0f;
                    for (int channel = 0; channel < channels; channel++)
                        sum += BitConverter.ToInt16(bytes, p + 2 * (i * channels + channel));

                    samples[i] = sum / (32768f * channels);
                }

                return SaveClip("Synthesized Line", samples, rate);
            }

            p += size + (size & 1);
        }

        return null;
    }

    private void WarnVoice()
    {
        if (voiceWarning) return;
        voiceWarning = true;
        Debug.LogWarning(
            "找不到可用的朗讀語音。Windows 請安裝相容的中文語音，或在 Recordings 指派錄音。",
            this);
    }

    private void StopVoiceWorker()
    {
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
        if (tts == null) return;

        try
        {
            if (!tts.HasExited) tts.Kill();
        }
        catch (InvalidOperationException) { }

        tts.Dispose();
        tts = null;
#endif
    }

    private void OnEnable()
    {
        if (music == null) return;
        music.Play();
        StartVoiceWorker();
    }

    private void OnDisable()
    {
        if (music != null) music.Stop();
        if (speech != null) speech.Stop();
        if (shoe != null) shoe.Stop();

        StopVoiceWorker();
        pending = requested = lastCue = null;
    }

    private void OnDestroy()
    {
        StopVoiceWorker();

        if (speech != null) Destroy(speech.gameObject);
        if (shoe != null) Destroy(shoe.gameObject);
        if (music != null) Destroy(music.gameObject);

        foreach (AudioClip clip in generated)
            if (clip != null) Destroy(clip);
    }
}