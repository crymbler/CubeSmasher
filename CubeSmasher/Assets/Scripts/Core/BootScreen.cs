using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CubeSmasher.Core
{
    public class BootScreen : MonoBehaviour
    {
        [Tooltip("Имя игровой сцены, которую нужно загрузить (как в Build Settings)")]
        [SerializeField] private string _gameSceneName = "CubeScene";

        [Tooltip("Префаб куба для водопада (без Rigidbody)")]
        [SerializeField] private GameObject _fallingCubePrefab;

        [Tooltip("Сколько кубов в водопаде")]
        [SerializeField, Range(10, 80)] private int _cubeCount = 40;

        [Tooltip("Скорость падения, единиц в секунду")]
        [SerializeField] private float _fallSpeed = 3f;

        [Tooltip("Ширина и высота области падения")]
        [SerializeField] private Vector2 _area = new Vector2(8f, 12f);

        [Tooltip("Глубина области: кубы распределяются по Z в этом диапазоне")]
        [SerializeField] private Vector2 _depthRange = new Vector2(-2f, 4f);

        [Header("Вид кубов")]
        [Tooltip("Минимальный и максимальный размер куба")]
        [SerializeField] private Vector2 _scaleRange = new Vector2(0.6f, 1.4f);

        [Tooltip("Полоса загрузки (необязательно)")]
        [SerializeField] private Slider _progressBar;

        [Tooltip("Минимальное время показа экрана, сек")]
        [SerializeField] private float _minShowSeconds = 1.5f;

        private readonly List<Transform> _cubes = new List<Transform>();

        private void Start()
        {
            SpawnCubes();
            StartCoroutine(LoadRoutine());
        }

        private void Update()
        {
            float bottom = -_area.y * 0.5f;
            for (int i = 0; i < _cubes.Count; i++)
            {
                Transform c = _cubes[i];
                Vector3 p = c.localPosition;
                p.y -= _fallSpeed * Time.deltaTime;
                if (p.y < bottom) p.y = SpawnHeight();
                c.localPosition = p;
            }
        }

        private float SpawnHeight()
        {
            return _area.y * 0.5f + Random.Range(0f, _area.y * 0.05f);
        }

        private void SpawnCubes()
        {
            if (_fallingCubePrefab == null) return;

            for (int i = 0; i < _cubeCount; i++)
            {
                GameObject c = Instantiate(_fallingCubePrefab, transform);

                PrepareCube(c);

                float x = Random.Range(-_area.x * 0.5f, _area.x * 0.5f);
                float y = Random.Range(-_area.y * 0.5f, _area.y * 0.5f);
                float z = Random.Range(_depthRange.x, _depthRange.y);
                c.transform.localPosition = new Vector3(x, y, z);
                c.transform.localRotation = Random.rotation;
                c.transform.localScale = Vector3.one * Random.Range(_scaleRange.x, _scaleRange.y);
                _cubes.Add(c.transform);
            }
        }

        private void PrepareCube(GameObject cube)
        {
            foreach (Rigidbody body in cube.GetComponentsInChildren<Rigidbody>(true))
            {
                body.isKinematic = true;
                body.detectCollisions = false;
            }

            foreach (Collider col in cube.GetComponentsInChildren<Collider>(true))
            {
                col.enabled = false;
            }

            foreach (ColorChanger changer in cube.GetComponentsInChildren<ColorChanger>(true))
            {
                changer.ApplyAcidColor();
            }
        }

        private IEnumerator LoadRoutine()
        {
            float started = Time.realtimeSinceStartup;

            AsyncOperation op = SceneManager.LoadSceneAsync(_gameSceneName);
            op.allowSceneActivation = false;

            while (op.progress < 0.9f)
            {
                if (_progressBar != null) _progressBar.value = op.progress;
                yield return null;
            }

            while (Time.realtimeSinceStartup - started < _minShowSeconds)
            {
                if (_progressBar != null) _progressBar.value = 0.95f;
                yield return null;
            }

            if (_progressBar != null) _progressBar.value = 1f;
            op.allowSceneActivation = true;
        }
    }
}