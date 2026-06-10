using System.Collections.Generic;
using UnityEngine;
using TMPro;

public class SpeakingPracticeManager : MonoBehaviour
{
    [System.Serializable]
    public class PracticeChapter
    {
        public string title;
        [TextArea(2, 6)] public string[] targetPhrases;
    }

    [Header("UI - World Space Canvas")]
    public TextMeshProUGUI promptText;
    public TextMeshProUGUI userInputText;
    public TextMeshProUGUI feedbackText;

    [Header("Materi Latihan (per Chapter)")]
    public List<PracticeChapter> chapters = new List<PracticeChapter>();

    private int currentChapter = 0;
    private int currentPhrase = 0;

    void Start()
    {
        if (chapters.Count == 0)
            LoadDefaultChapters();
        ShowCurrentPrompt();
    }

    public void SetChapter(int index)
    {
        if (index < 0 || index >= chapters.Count) return;
        currentChapter = index;
        currentPhrase = 0;
        ShowCurrentPrompt();
    }

    void ShowCurrentPrompt()
    {
        if (feedbackText != null) feedbackText.text = "";
        if (userInputText != null) userInputText.text = "";

        string target = GetCurrentTarget();
        if (promptText != null)
            promptText.text = string.IsNullOrEmpty(target)
                ? "Practice selesai!"
                : "Say: \"" + target + "\"";
    }

    string GetCurrentTarget()
    {
        if (currentChapter < 0 || currentChapter >= chapters.Count) return "";
        var phrases = chapters[currentChapter].targetPhrases;
        if (phrases == null || currentPhrase >= phrases.Length) return "";
        return phrases[currentPhrase];
    }

    // Tampilkan ucapan user real-time (hasil sementara)
    public void ShowListening(string partial)
    {
        if (userInputText != null)
            userInputText.text = "You: " + partial;
    }

    public void CheckSpeech(string recognized)
    {
        if (userInputText != null)
            userInputText.text = "You: " + recognized;

        string target = GetCurrentTarget();
        if (string.IsNullOrEmpty(target)) return;

        if (IsMatch(recognized, target))
        {
            if (feedbackText != null) feedbackText.text = "Great! Correct!";
            Invoke(nameof(NextPhrase), 1.5f);
        }
        else
        {
            if (feedbackText != null)
                feedbackText.text = "Try again. Target: \"" + target + "\"";
        }
    }

    void NextPhrase()
    {
        currentPhrase++;
        ShowCurrentPrompt();
    }

    bool IsMatch(string a, string b)
    {
        string na = Normalize(a);
        string nb = Normalize(b);
        if (na == nb) return true;
        return na.Contains(nb) || nb.Contains(na);
    }

    string Normalize(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        s = s.ToLowerInvariant().Trim();
        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        foreach (char c in s)
        {
            if (char.IsLetterOrDigit(c)) sb.Append(c);
            else if (char.IsWhiteSpace(c)) sb.Append(' ');
        }
        return string.Join(" ", sb.ToString().Split(new[] { ' ' },
            System.StringSplitOptions.RemoveEmptyEntries));
    }

    void LoadDefaultChapters()
    {
        chapters = new List<PracticeChapter>
        {
            new PracticeChapter {
                title = "Chapter 1 - Greetings",
                targetPhrases = new[] {
                    "hello", "hi", "good morning", "good afternoon", "good evening",
                    "how are you", "i am fine", "i am okay"
                }
            },
            new PracticeChapter {
                title = "Chapter 1 - Self Introduction",
                targetPhrases = new[] {
                    "what is your name", "my name is", "i am from", "where are you from",
                    "how old are you", "i am thirteen", "i am twelve", "i go to school"
                }
            },
            new PracticeChapter {
                title = "Chapter 1 - Hobbies",
                targetPhrases = new[] {
                    "what is your hobby", "my hobby is", "i like fishing", "i like reading",
                    "i like cycling", "i like playing badminton"
                }
            },
            new PracticeChapter {
                title = "Chapter 1 - Introducing & Parting",
                targetPhrases = new[] {
                    "this is my friend", "nice to meet you", "nice to meet you too",
                    "bye", "goodbye", "see you later"
                }
            },
            new PracticeChapter {
                title = "Chapter 2 - Food",
                targetPhrases = new[] {
                    "what is your favorite food", "my favorite food is",
                    "it is sweet", "it is salty", "it is spicy", "it is delicious",
                    "i am hungry", "let us eat"
                }
            },
            new PracticeChapter {
                title = "Chapter 3 - Home",
                targetPhrases = new[] {
                    "where do you live", "i live in a house", "my house has",
                    "there is a bedroom", "there is a living room",
                    "the book is on the table", "the bag is under the chair",
                    "i clean my room", "i wash the dishes", "i sweep the floor"
                }
            },
            new PracticeChapter {
                title = "Chapter 4 - School Activities",
                targetPhrases = new[] {
                    "what is your schedule", "i have english class",
                    "what day is it today", "it is monday", "it is tuesday",
                    "what time is it", "it is seven o clock", "it is eight o clock",
                    "i study mathematics", "i study science", "i study english",
                    "i do my homework", "i read a book"
                }
            },
            new PracticeChapter {
                title = "Chapter 5 - School Buildings",
                targetPhrases = new[] {
                    "where is the library", "where is the canteen",
                    "the library is next to", "the canteen is beside",
                    "i join drama club", "i join sports club",
                    "my school has", "the school festival is"
                }
            },
            new PracticeChapter {
                title = "General",
                targetPhrases = new[] {
                    "yes", "no", "i do not know", "can you repeat",
                    "thank you", "you are welcome", "sorry", "excuse me"
                }
            }
        };
    }
}
