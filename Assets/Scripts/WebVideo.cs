using UnityEngine;
using UnityEngine.Video;
using System.IO;

public class WebVideo : MonoBehaviour
{
    public string fileName = "intro.mp4";

    void Start()
    {
        var vp = GetComponent<VideoPlayer>();
        vp.source = VideoSource.Url;
        vp.url = Path.Combine(Application.streamingAssetsPath, fileName);
        vp.Prepare();
        vp.prepareCompleted += p => p.Play();
    }
}