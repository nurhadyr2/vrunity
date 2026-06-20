using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;
using TMPro;

public class NPCManager : MonoBehaviour
{
    [Header("Gemini API")]
    public string apiKey = "";

    [Header("Gemini TTS")]
    public string voiceName = "Kore";
    public AudioSource audioSource;

    [Header("Animasi NPC")]
    [Tooltip("Animator NPC dengan parameter bool 'IsTalking'. Kosong = ambil otomatis dari GameObject ini / child.")]
    public Animator npcAnimator;
    [Tooltip("Nama parameter bool di Animator Controller.")]
    public string talkingParam = "IsTalking";

    private const string ttsModel = "gemini-2.5-flash-preview-tts";

    [Header("UI - World Space Canvas")]
    public TextMeshProUGUI npcResponseText;
    public TextMeshProUGUI userInputText;

    [Header("UI - Skor Akhir Sesi")]
    [Tooltip("Panel yang ditampilkan saat sesi berakhir (boleh kosong).")]
    public GameObject scorePanel;
    [Tooltip("Teks tempat skor & feedback ditampilkan. Kosong = pakai npcResponseText.")]
    public TextMeshProUGUI scoreText;
    [Tooltip("Berapa detik panel skor ditahan sebelum kembali ke menu.")]
    public float scoreDisplaySeconds = 6f;

    [Header("NPC Settings")]
    [TextArea(3, 5)]
    public string systemPrompt = "You are Elizabeth Warren, a friendly English teacher NPC in a VR learning app for Indonesian SMP grade 7 students. Based on 'English for Nusantara' textbook. Topics: greetings, self-introduction, hobbies, food, home, school. Always respond in English. Keep responses SHORT (1-2 sentences max). Be friendly and encouraging. Gently correct grammar mistakes.";

    private string geminiURL = "https://generativelanguage.googleapis.com/v1beta/models/gemini-2.5-flash-lite:generateContent";
    private string TtsURL => "https://generativelanguage.googleapis.com/v1beta/models/" + ttsModel + ":generateContent";

    private List<Dictionary<string, string>> conversationHistory = new List<Dictionary<string, string>>();
    private readonly List<string> userUtterances = new List<string>();
    private bool isProcessing = false;
    private bool isSpeaking = false; 

    public bool IsBusy => isProcessing || isSpeaking || (audioSource != null && audioSource.isPlaying);

    void Start()
    {
        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();

        if (npcAnimator == null)
            npcAnimator = GetComponentInChildren<Animator>();

        SetTalking(false);
    }

    void SetTalking(bool talking)
    {
        if (npcAnimator != null && !string.IsNullOrEmpty(talkingParam))
            npcAnimator.SetBool(talkingParam, talking);
    }

    public void ShowListening(string partial)
    {
        if (userInputText != null)
            userInputText.text = "You: " + partial;
    }

    public void SpeakGoodbyeAndEnd(string goodbyeText, string sceneName)
    {
        StopAllCoroutines();
        isProcessing = false;

        if (userInputText != null) userInputText.text = "";

        StartCoroutine(GoodbyeRoutine(goodbyeText, sceneName));
    }

    IEnumerator GoodbyeRoutine(string text, string sceneName)
    {
        isProcessing = true;

        if (audioSource != null && audioSource.isPlaying)
            audioSource.Stop();

        string scoreLine = "Calculating your score...";
        ShowScore(scoreLine);
        yield return RequestSpeakingScore(result => scoreLine = result);
        ShowScore(scoreLine);

        isProcessing = false;
        isSpeaking = true;

        // Kalau skor & teks NPC berbagi UI yang sama, gabungkan agar skor
        // tidak langsung ketimpa oleh salam perpisahan.
        bool scoreSharesNpcText = scoreText == null || scoreText == npcResponseText;
        if (scoreSharesNpcText)
            ShowScore(scoreLine + "\n\nAlex: " + text);
        else if (npcResponseText != null)
            npcResponseText.text = "Alex: " + text;

        yield return GeminiTTS(text);

        if (audioSource != null && audioSource.isPlaying)
        {
            SetTalking(true);
            while (audioSource.isPlaying)
                yield return null;
        }

        SetTalking(false);
        isSpeaking = false;

        yield return new WaitForSeconds(scoreDisplaySeconds);

        SceneManager.LoadScene(sceneName);
    }

    void ShowScore(string content)
    {
        if (scorePanel != null) scorePanel.SetActive(true);
        if (scoreText != null) scoreText.text = content;
        else if (npcResponseText != null) npcResponseText.text = content;
    }

    IEnumerator RequestSpeakingScore(System.Action<string> onDone)
    {
        if (userUtterances.Count == 0)
        {
            onDone("No speech was recorded this session.");
            yield break;
        }

        System.Text.StringBuilder transcript = new System.Text.StringBuilder();
        foreach (string u in userUtterances)
            transcript.Append("- ").Append(u).Append("\\n");

        string scoringPrompt =
            "You are an English speaking coach for an Indonesian grade-7 student. " +
            "Below are the English sentences the student spoke during a conversation " +
            "(these are speech-to-text transcripts, so judge grammar, vocabulary, and " +
            "sentence correctness, NOT audio). Give an overall speaking score from 0 to 100. " +
            "Respond in EXACTLY this format and nothing else: " +
            "SCORE: <number> | <one short encouraging feedback sentence>. " +
            "Sentences:\\n" + transcript.ToString();

        string body =
            "{\"contents\":[{\"role\":\"user\",\"parts\":[{\"text\":\"" +
            EscapeJSON(scoringPrompt) + "\"}]}]," +
            "\"generationConfig\":{\"maxOutputTokens\":120,\"temperature\":0.3}}";

        string raw = "";
        UnityWebRequest req = new UnityWebRequest(geminiURL + "?key=" + apiKey, "POST");
        req.uploadHandler = new UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(body));
        req.downloadHandler = new DownloadHandlerBuffer();
        req.SetRequestHeader("Content-Type", "application/json");
        req.timeout = 15;

        yield return req.SendWebRequest();

        if (req.result == UnityWebRequest.Result.Success)
            raw = ParseGeminiResponse(req.downloadHandler.text);
        else
            Debug.LogWarning("Score request error " + req.responseCode + ": " + req.downloadHandler.text);

        Debug.Log("[Score] Utterances=" + userUtterances.Count + " | raw='" + raw + "'");
        onDone(FormatScore(raw));
    }

    string FormatScore(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return "Speaking Score: -\nGreat effort! Keep practicing.";

        string score = "";
        string feedback = raw.Trim();

        int sIdx = raw.IndexOf("SCORE:", System.StringComparison.OrdinalIgnoreCase);
        if (sIdx >= 0)
        {
            string after = raw.Substring(sIdx + 6);
            System.Text.StringBuilder num = new System.Text.StringBuilder();
            foreach (char c in after)
            {
                if (char.IsDigit(c)) num.Append(c);
                else if (num.Length > 0) break;
            }
            score = num.ToString();

            int bar = after.IndexOf('|');
            feedback = bar >= 0 ? after.Substring(bar + 1).Trim() : after.Trim();
        }

        string scoreLabel = string.IsNullOrEmpty(score) ? "-" : score + " / 100";
        return "Speaking Score: " + scoreLabel + "\n" + feedback;
    }

    // Catat ucapan user untuk skoring akhir sesi tanpa memanggil NPC.
    // Dipakai mode Speaking Practice yang tidak lewat ProcessUserInput.
    public void RecordUtterance(string userText)
    {
        if (!string.IsNullOrWhiteSpace(userText))
            userUtterances.Add(userText.Trim());
    }

    public void ProcessUserInput(string userText)
    {
        if (isProcessing) return;

        if (!string.IsNullOrWhiteSpace(userText))
            userUtterances.Add(userText.Trim());

        if (userInputText != null)
            userInputText.text = "You: " + userText;

        if (npcResponseText != null)
            npcResponseText.text = "Alex: ...";

        StartCoroutine(SendToGemini(userText));
    }

    IEnumerator SendToGemini(string userText)
    {
        isProcessing = true;

        conversationHistory.Add(new Dictionary<string, string> {
            { "role", "user" }, { "text", userText }
        });

        if (conversationHistory.Count > 10)
            conversationHistory.RemoveAt(0);

        string jsonBody = BuildGeminiJSON();
        string reply = "";

        int maxAttempts = 3;
        for (int attempt = 1; attempt <= maxAttempts; attempt++)
        {
            UnityWebRequest req = new UnityWebRequest(geminiURL + "?key=" + apiKey, "POST");
            req.uploadHandler = new UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(jsonBody));
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            req.timeout = 15;

            yield return req.SendWebRequest();

            if (req.result == UnityWebRequest.Result.Success)
            {
                reply = ParseGeminiResponse(req.downloadHandler.text);
                if (string.IsNullOrEmpty(reply))
                    reply = "I am not sure how to respond. Can you repeat that?";
                break;
            }

            if (req.responseCode == 429 && attempt < maxAttempts)
            {
                if (npcResponseText != null)
                    npcResponseText.text = "Alex: ...";
                yield return new WaitForSeconds(attempt * 5f);
                continue;
            }

            Debug.LogWarning("Gemini error " + req.responseCode + ": " + req.downloadHandler.text);
            reply = GetFallbackResponse(conversationHistory.Count);
            break;
        }

        conversationHistory.Add(new Dictionary<string, string> {
            { "role", "model" }, { "text", reply }
        });

        ShowResponse(reply);
        isProcessing = false;
    }

    string BuildGeminiJSON()
    {
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        sb.Append("{");
        sb.Append("\"system_instruction\":{\"parts\":[{\"text\":\"" + EscapeJSON(systemPrompt) + "\"}]},");
        sb.Append("\"contents\":[");

        for (int i = 0; i < conversationHistory.Count; i++)
        {
            if (i > 0) sb.Append(",");
            sb.Append("{\"role\":\"" + conversationHistory[i]["role"] + "\",");
            sb.Append("\"parts\":[{\"text\":\"" + EscapeJSON(conversationHistory[i]["text"]) + "\"}]}");
        }

        sb.Append("],");
        sb.Append("\"generationConfig\":{\"maxOutputTokens\":100,\"temperature\":0.7}");
        sb.Append("}");

        return sb.ToString();
    }

    string EscapeJSON(string text)
    {
        return text
            .Replace("\\", "\\\\")
            .Replace("\"", "\\\"")
            .Replace("\n", "\\n")
            .Replace("\r", "\\r")
            .Replace("\t", "\\t");
    }

    string ParseGeminiResponse(string json)
    {
        try
        {
            string marker = "\"text\": \"";
            int start = json.IndexOf(marker);
            if (start < 0)
            {
                marker = "\"text\":\"";
                start = json.IndexOf(marker);
            }
            if (start < 0) return "";

            start += marker.Length;
            int end = start;

            while (end < json.Length)
            {
                if (json[end] == '"' && json[end - 1] != '\\') break;
                end++;
            }

            string result = json.Substring(start, end - start);
            return result
                .Replace("\\n", " ")
                .Replace("\\\"", "\"")
                .Replace("\\'", "'")
                .Trim();
        }
        catch (System.Exception e)
        {
            Debug.LogError("Parse error: " + e.Message);
            return "";
        }
    }

    string GetFallbackResponse(int turn)
    {
        string[] fallbacks = {
            "Sorry, I did not catch that. Can you say it again?",
            "Hmm, let me think... Could you repeat that please?",
            "I am having trouble connecting. Please try again!"
        };
        return fallbacks[turn % fallbacks.Length];
    }

    void ShowResponse(string reply)
    {
        if (npcResponseText != null)
            npcResponseText.text = "Alex: " + reply;

        SpeakTTS(reply);
    }

    void SpeakTTS(string text)
    {
        if (audioSource != null && audioSource.isPlaying)
            audioSource.Stop();

        isSpeaking = true; 
        StartCoroutine(SpeakRoutine(text));
    }

    IEnumerator SpeakRoutine(string text)
    {
        yield return GeminiTTS(text);

        if (audioSource != null && audioSource.isPlaying)
        {
            SetTalking(true);
            while (audioSource.isPlaying)
                yield return null;
        }

        SetTalking(false);
        isSpeaking = false;
    }

    IEnumerator GeminiTTS(string text)
    {
        string spoken = "Say clearly: " + text;
        string body =
            "{\"contents\":[{\"parts\":[{\"text\":\"" + EscapeJSON(spoken) + "\"}]}]," +
            "\"generationConfig\":{\"responseModalities\":[\"AUDIO\"]," +
            "\"speechConfig\":{\"voiceConfig\":{\"prebuiltVoiceConfig\":{\"voiceName\":\"" +
            voiceName + "\"}}}}}";

        UnityWebRequest req = new UnityWebRequest(TtsURL + "?key=" + apiKey, "POST");
        req.uploadHandler = new UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(body));
        req.downloadHandler = new DownloadHandlerBuffer();
        req.SetRequestHeader("Content-Type", "application/json");
        req.timeout = 20;

        yield return req.SendWebRequest();

        if (req.result != UnityWebRequest.Result.Success)
        {
            yield return GoogleFreeTTS(text);
            yield break;
        }

        string b64 = ExtractInlineAudio(req.downloadHandler.text);
        if (string.IsNullOrEmpty(b64))
        {
            yield return GoogleFreeTTS(text);
            yield break;
        }

        byte[] pcm = System.Convert.FromBase64String(b64);
        AudioClip clip = PcmToAudioClip(pcm, 24000);
        if (clip != null && audioSource != null)
        {
            audioSource.clip = clip;
            audioSource.Play();
        }
    }

    IEnumerator GoogleFreeTTS(string text)
    {
        string url = "https://translate.google.com/translate_tts?ie=UTF-8&client=tw-ob&tl=en&q="
            + UnityWebRequest.EscapeURL(text);

        using (UnityWebRequest www = UnityWebRequestMultimedia.GetAudioClip(url, AudioType.MPEG))
        {
            yield return www.SendWebRequest();

            if (www.result == UnityWebRequest.Result.Success)
            {
                AudioClip clip = DownloadHandlerAudioClip.GetContent(www);
                if (clip != null && audioSource != null)
                {
                    audioSource.clip = clip;
                    audioSource.Play();
                }
            }
            else
            {
                Debug.LogWarning("Fallback TTS error: " + www.error);
            }
        }
    }

    string ExtractInlineAudio(string json)
    {
        int idx = json.IndexOf("inlineData");
        if (idx < 0) idx = json.IndexOf("inline_data");
        if (idx < 0) return "";

        string marker = "\"data\"";
        int d = json.IndexOf(marker, idx);
        if (d < 0) return "";
        int q1 = json.IndexOf('"', d + marker.Length);
        if (q1 < 0) return "";
        q1++;
        int q2 = json.IndexOf('"', q1);
        if (q2 < 0) return "";
        return json.Substring(q1, q2 - q1);
    }

    AudioClip PcmToAudioClip(byte[] pcm, int sampleRate)
    {
        int sampleCount = pcm.Length / 2;
        if (sampleCount == 0) return null;
        float[] samples = new float[sampleCount];
        for (int i = 0; i < sampleCount; i++)
        {
            short s = (short)(pcm[i * 2] | (pcm[i * 2 + 1] << 8));
            samples[i] = s / 32768f;
        }
        AudioClip clip = AudioClip.Create("AlexTTS", sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
