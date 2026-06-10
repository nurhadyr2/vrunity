using UnityEngine;
using UnityEngine.SceneManagement;

public class MenuManager : MonoBehaviour
{
    [Header("Panels")]
    public GameObject welcomePanel;
    public GameObject lessonsPanel;
    public GameObject aboutPanel;

    [Header("Nama Scene")]
    public string freeConversationScene = "FreeConversation";
    public string speakingPracticeScene = "SpeakingPractice";
    public string menuScene = "MainMenu";

    void Start()
    {
        ShowWelcome();
    }

    public void ShowWelcome()
    {
        welcomePanel.SetActive(true);
        lessonsPanel.SetActive(false);
        aboutPanel.SetActive(false);
    }

    public void ShowLessons()
    {
        welcomePanel.SetActive(false);
        lessonsPanel.SetActive(true);
        aboutPanel.SetActive(false);
    }

    public void ShowAbout()
    {
        welcomePanel.SetActive(false);
        lessonsPanel.SetActive(false);
        aboutPanel.SetActive(true);
    }

    public void StartFreeConversation()
    {
        SceneManager.LoadScene(freeConversationScene);
    }

    public void StartSpeakingPractice()
    {
        SceneManager.LoadScene(speakingPracticeScene);
    }

    public void BackToMenu()
    {
        SceneManager.LoadScene(menuScene);
    }
}
