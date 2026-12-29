using System;
using System.IO;
using UnityEngine;
using CubeSmasher.Core.Interfaces;
using CubeSmasher.Infrastructure;

public class PromoShooter : MonoBehaviour
{
    [SerializeField] private int _superSize = 2; // 2 => 3840x2160 при Game view 1920x1080

    private string _dir;
    private int _index;
    private float _burstEnd;

    private void Start()
    {
        _dir = Path.Combine(Application.dataPath, "..", "Screenshots");
        Directory.CreateDirectory(_dir);
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.F12)) Shot();                       // одиночный кадр
        if (Input.GetKeyDown(KeyCode.F11)) _burstEnd = Time.unscaledTime + 0.6f; // серия 0.6 с
        if (_burstEnd > 0f)
        {
            Shot();
            if (Time.unscaledTime >= _burstEnd) _burstEnd = 0f;
        }
        if (Input.GetKeyDown(KeyCode.F9))                                 // +100 млн на баланс
            ServiceLocator.Instance.Get<IWallet>()?.Add(100_000_000);
    }

    private void Shot()
    {
        string name = $"shot_{DateTime.Now:HHmmss}_{_index++:000}.png";
        ScreenCapture.CaptureScreenshot(Path.Combine(_dir, name), _superSize);
    }
}