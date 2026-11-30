using System;
using CubeSmasher.Data.Configs;
using UnityEngine;
using Random = UnityEngine.Random;

public class FractureSystem
{
    private readonly Func<CarPart, CarPart> _getPartMethod;
    private readonly FractureCalculator _calculator;
    private readonly PhysicsConfig _config;

    private float _explosionForce = 300f;
    private float _explosionRadius = 2f;

    public FractureSystem(Func<CarPart, CarPart> getPartMethod, FractureCalculator calculator, PhysicsConfig config)
    {
        _getPartMethod = getPartMethod;
        _calculator = calculator;
        _config = config;
    }

    // БЫЛО: public void ProcessFracture(...)
    // СТАЛО:
    public int ProcessFracture(CarPart destroyedPart, int currentStage, Action<CarPart> onPartDestroyedCallback,
                               Action<CarPart> onFragmentSpawned = null)
    {
        if (!_calculator.TrySplit(destroyedPart.Generation, _config.BaseSplitChance))
            return 0; // Возвращаем 0, если деталь не разделилась

        int fragmentsCount = Random.Range(2, 5);
        int nextGeneration = destroyedPart.Generation + 1;
        float newHp = _calculator.CalculateHP(nextGeneration, currentStage);

        for (int i = 0; i < fragmentsCount; i++)
        {
            CarPart fragment = _getPartMethod(destroyedPart.SourcePrefab);
            if (fragment == null) continue;

            fragment.transform.localScale = destroyedPart.transform.localScale * _config.SplitScaleMultiplier;

            Vector3 randomOffset = Random.insideUnitSphere * 0.2f;
            fragment.transform.position = destroyedPart.transform.position + randomOffset;

            // Включаем ПОСЛЕ того, как задали позицию и масштаб.
            // Раньше объект включался в пуле, где лежал на старом месте,
            // и его протаскивало по столу.
            fragment.gameObject.SetActive(true);

            // ResetState() гасил скорость, пока объект был выключен — это не применяется.
            // Гасим сейчас, уже у активного тела.
            if (fragment.TryGetComponent(out Rigidbody rb))
            {
                rb.velocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.AddExplosionForce(_explosionForce, destroyedPart.transform.position, _explosionRadius);
            }

            fragment.Setup(nextGeneration, newHp);
            fragment.OnDestroyed += onPartDestroyedCallback;

            // Сообщаем наружу, что появился новый осколок (нужно для гниения)
            onFragmentSpawned?.Invoke(fragment);
        }

        return fragmentsCount; // Возвращаем количество созданных осколков
    }
}