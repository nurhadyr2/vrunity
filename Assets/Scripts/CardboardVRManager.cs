using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Management;
#if CARDBOARD_XR
using Google.XR.Cardboard;
#endif

public class CardboardVRManager : MonoBehaviour
{
    [Header("Orientasi")]
    public bool forceLandscapeInVR = true;
    public ScreenOrientation portraitOnExit = ScreenOrientation.Portrait;

    [Header("Performa")]
    public int vrTargetFrameRate = 60;

    [Header("Menu")]
    public string menuScene = "MainMenu";

    private bool xrStarted = false;

    IEnumerator Start()
    {
        if (forceLandscapeInVR)
            Screen.orientation = ScreenOrientation.LandscapeLeft;

        Application.targetFrameRate = vrTargetFrameRate;

        yield return StartXR();
    }

    IEnumerator StartXR()
    {
        var mgr = XRGeneralSettings.Instance.Manager;

        if (mgr.activeLoader != null)
        {
            xrStarted = true;
            yield break;
        }

        yield return mgr.InitializeLoader();

        if (mgr.activeLoader == null)
        {
            Debug.LogError("Cardboard XR loader gagal inisialisasi. Cek XR Plug-in Management (Android).");
            yield break;
        }

        mgr.StartSubsystems();
        xrStarted = true;
    }

    void StopXR()
    {
        if (!xrStarted) return;

        var mgr = XRGeneralSettings.Instance.Manager;
        mgr.StopSubsystems();
        mgr.DeinitializeLoader();
        xrStarted = false;
    }

#if CARDBOARD_XR
    void Update()
    {
        if (Api.HasNewDeviceParams())
            Api.ReloadDeviceParams();

        if (Api.IsCloseButtonPressed)
            ExitVR();

        Api.UpdateScreenParams();
    }
#endif

    public void ExitVR()
    {
        StopXR();
        Screen.orientation = portraitOnExit;
        SceneManager.LoadScene(menuScene);
    }

    void OnDestroy()
    {
        StopXR();
        Screen.orientation = portraitOnExit;
    }
}
