using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Android;
using UnityEngine.SceneManagement;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using UnityEngine.Windows.Speech;
#endif

public enum STTMode { FreeConversation, SpeakingPractice }

public class AndroidSTTManager : MonoBehaviour
{
    [Header("Mode aktif (di-set oleh menu)")]
    public STTMode mode = STTMode.FreeConversation;

    [Header("Auto Listen")]
    public bool autoListen = true;
    [Tooltip("Jeda (detik) sebelum mulai mendengar lagi, beri waktu recognizer siap penuh.")]
    public float rearmDelay = 0.6f;

    [Header("Referensi")]
    public SpeakingPracticeManager practiceManager;

    [Header("Akhiri Sesi dengan Suara")]
    [Tooltip("Scene menu utama yang dituju saat sesi diakhiri.")]
    public string mainMenuScene = "MainMenu";
    [Tooltip("Kalimat perpisahan yang diucapkan NPC sebelum kembali ke menu.")]
    public string goodbyeMessage = "Goodbye! See you next time. Keep practicing!";
    [Tooltip("Frasa yang akan mengakhiri sesi. Pencocokan per-kata (tidak case sensitive).")]
    public string[] endPhrases =
    {
        "lets end", "let's end", "let us end",
        "end session", "end the session", "i want to end"
    };

    private NPCManager npcManager;
    private bool sessionEnding = false;
    private bool isListening = false;
    private float nextListenTime = 0f;

    private readonly Queue<string> pendingResults = new Queue<string>();
    private readonly Queue<string> partialResults = new Queue<string>();
    private readonly object lockObj = new object();

#if UNITY_ANDROID && !UNITY_EDITOR
    private AndroidJavaObject speechRecognizer;
    private AndroidJavaObject activity;
    private STTListener listener;
#endif

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    private DictationRecognizer dictation;
#endif

    void Start()
    {
        npcManager = GetComponent<NPCManager>();

#if UNITY_ANDROID && !UNITY_EDITOR
        InitRecognizer();
#elif UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        InitDictation();
#endif
    }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    void InitDictation()
    {
        dictation = new DictationRecognizer();
        dictation.DictationResult += (text, confidence) =>
        {
            isListening = false;
            EnqueueResult(text);
        };
        dictation.DictationHypothesis += (text) =>
        {
            EnqueuePartial(text); // real-time saat masih ngomong
        };
        dictation.DictationError += (error, hresult) =>
        {
            isListening = false;
        };
    }
#endif

#if UNITY_ANDROID && !UNITY_EDITOR
    void InitRecognizer()
    {
        AndroidJavaClass unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
        activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");

        if (!Permission.HasUserAuthorizedPermission(Permission.Microphone))
            Permission.RequestUserPermission(Permission.Microphone);

        listener = new STTListener(this);

        activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
        {
            AndroidJavaClass srClass = new AndroidJavaClass("android.speech.SpeechRecognizer");
            speechRecognizer = srClass.CallStatic<AndroidJavaObject>("createSpeechRecognizer", activity);
            speechRecognizer.Call("setRecognitionListener", listener);
        }));
    }
#endif

    public void StartListening()
    {
        if (isListening) return;

#if UNITY_ANDROID && !UNITY_EDITOR
        if (!Permission.HasUserAuthorizedPermission(Permission.Microphone))
        {
            Permission.RequestUserPermission(Permission.Microphone);
            return;
        }

        isListening = true;
        activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
        {
            AndroidJavaObject intent = new AndroidJavaObject("android.content.Intent",
                "android.speech.action.RECOGNIZE_SPEECH");
            intent.Call<AndroidJavaObject>("putExtra",
                "android.speech.extra.LANGUAGE_MODEL", "free_form");
            intent.Call<AndroidJavaObject>("putExtra",
                "android.speech.extra.LANGUAGE", "en-US");
            intent.Call<AndroidJavaObject>("putExtra",
                "android.speech.extra.MAX_RESULTS", 1);
            intent.Call<AndroidJavaObject>("putExtra",
                "android.speech.extra.PARTIAL_RESULTS", true);
            intent.Call<AndroidJavaObject>("putExtra",
                "android.speech.extra.SPEECH_INPUT_COMPLETE_SILENCE_LENGTH_MILLIS", 1200L);

            speechRecognizer.Call("startListening", intent);
        }));
#elif UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        if (dictation != null && dictation.Status != SpeechSystemStatus.Running)
        {
            isListening = true;
            dictation.Start();
        }
#endif
    }

    public void StopListening()
    {
        isListening = false;
#if UNITY_ANDROID && !UNITY_EDITOR
        if (activity != null && speechRecognizer != null)
            activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
                speechRecognizer.Call("stopListening")));
#elif UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        if (dictation != null && dictation.Status == SpeechSystemStatus.Running)
            dictation.Stop();
#endif
    }

    public void EnqueueResult(string text)
    {
        lock (lockObj) { pendingResults.Enqueue(text); }
    }

    public void EnqueuePartial(string text)
    {
        lock (lockObj) { partialResults.Enqueue(text); }
    }

    void RoutePartial(string text)
    {
        if (practiceManager != null) practiceManager.ShowListening(text);
        else if (npcManager != null) npcManager.ShowListening(text);
    }

    public void OnListeningFinished()
    {
        isListening = false;
    }

    void RouteResult(string text)
    {
        if (!sessionEnding && IsEndPhrase(text))
        {
            EndSession();
            return;
        }

        if (mode == STTMode.SpeakingPractice && practiceManager != null)
            practiceManager.CheckSpeech(text);
        else if (mode == STTMode.FreeConversation && npcManager != null)
            npcManager.ProcessUserInput(text);
        else if (practiceManager != null)
            practiceManager.CheckSpeech(text);
        else if (npcManager != null)
            npcManager.ProcessUserInput(text);
    }

    public void TestInput(string fakeInput)
    {
        RouteResult(fakeInput);
    }

    bool IsEndPhrase(string text)
    {
        string n = " " + NormalizeText(text) + " ";
        if (string.IsNullOrWhiteSpace(n)) return false;

        foreach (string phrase in endPhrases)
        {
            string p = NormalizeText(phrase);
            if (string.IsNullOrEmpty(p)) continue;
            if (n.Contains(" " + p + " ")) return true; // cocok per-kata
        }
        return false;
    }

    string NormalizeText(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        s = s.ToLowerInvariant().Trim();
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        foreach (char c in s)
        {
            if (char.IsLetterOrDigit(c)) sb.Append(c);
            else if (char.IsWhiteSpace(c)) sb.Append(' ');
        }
        return string.Join(" ", sb.ToString().Split(
            new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries));
    }

    void EndSession()
    {
        if (sessionEnding) return;
        sessionEnding = true;

        // Hentikan mendengar agar mic tidak menyala lagi selama transisi.
        autoListen = false;
        StopListening();

        if (npcManager != null)
        {
            // NPC ucapkan salam perpisahan (TTS), lalu pindah ke menu.
            npcManager.SpeakGoodbyeAndEnd(goodbyeMessage, mainMenuScene);
        }
        else
        {
            // Mode practice tanpa NPC: tampilkan pesan singkat lalu pindah.
            if (practiceManager != null && practiceManager.feedbackText != null)
                practiceManager.feedbackText.text = goodbyeMessage;
            StartCoroutine(LoadMenuAfter(1.5f));
        }
    }

    IEnumerator LoadMenuAfter(float seconds)
    {
        yield return new WaitForSeconds(seconds);
        SceneManager.LoadScene(mainMenuScene);
    }

    void Update()
    {
        lock (lockObj)
        {
            // Hasil sementara (real-time) → tampilkan saja, jangan diproses
            while (partialResults.Count > 0)
            {
                string p = partialResults.Dequeue();
                if (!string.IsNullOrEmpty(p))
                    RoutePartial(p);
            }

            while (pendingResults.Count > 0)
            {
                string text = pendingResults.Dequeue();
                isListening = false;
                nextListenTime = Time.time + rearmDelay;
                if (!string.IsNullOrEmpty(text))
                    RouteResult(text);
            }
        }

        if (autoListen && !isListening && Time.time >= nextListenTime
            && (npcManager == null || !npcManager.IsBusy))
        {
            nextListenTime = Time.time + rearmDelay;
            StartListening();
        }

#if UNITY_EDITOR
        if (Input.GetKeyDown(KeyCode.T)) TestInput("Hello, what is your name?");
        if (Input.GetKeyDown(KeyCode.Y)) TestInput("My hobby is reading books.");
        if (Input.GetKeyDown(KeyCode.E)) TestInput("Okay, lets end.");
#endif
    }

    void OnDestroy()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (activity != null && speechRecognizer != null)
            activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
            {
                speechRecognizer.Call("destroy");
            }));
#elif UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        if (dictation != null)
        {
            if (dictation.Status == SpeechSystemStatus.Running) dictation.Stop();
            dictation.Dispose();
        }
#endif
    }
}

#if UNITY_ANDROID && !UNITY_EDITOR
public class STTListener : AndroidJavaProxy
{
    private readonly AndroidSTTManager manager;

    public STTListener(AndroidSTTManager mgr)
        : base("android.speech.RecognitionListener")
    {
        manager = mgr;
    }

    void onResults(AndroidJavaObject results)
    {
        AndroidJavaObject list = results.Call<AndroidJavaObject>(
            "getStringArrayList", "results_recognition");
        if (list != null)
        {
            int size = list.Call<int>("size");
            if (size > 0)
            {
                string best = list.Call<string>("get", 0);
                manager.EnqueueResult(best);
                return;
            }
        }
        manager.OnListeningFinished();
    }

    void onError(int error)
    {
        manager.OnListeningFinished();
    }

    void onReadyForSpeech(AndroidJavaObject parms) { }
    void onBeginningOfSpeech() { }
    void onRmsChanged(float rmsdB) { }
    void onBufferReceived(AndroidJavaObject buffer) { }
    void onEndOfSpeech() { }
    void onPartialResults(AndroidJavaObject partial)
    {
        AndroidJavaObject list = partial.Call<AndroidJavaObject>(
            "getStringArrayList", "results_recognition");
        if (list != null && list.Call<int>("size") > 0)
            manager.EnqueuePartial(list.Call<string>("get", 0));
    }
    void onEvent(int eventType, AndroidJavaObject parms) { }
}
#endif
