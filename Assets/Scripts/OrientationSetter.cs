using UnityEngine;

public class OrientationSetter : MonoBehaviour
{
    public enum Mode { Portrait, Landscape }

    [Header("Orientasi untuk scene ini")]
    public Mode orientation = Mode.Landscape;

    void Awake()
    {
        Screen.orientation = (orientation == Mode.Portrait)
            ? ScreenOrientation.Portrait
            : ScreenOrientation.LandscapeLeft;
    }
}
