using UnityEngine;

namespace CubeSmasher.UI
{
    /// <summary>
    /// Процедурный звук раскола детали: короткий низкий хруст, а не шипение и не звон.
    ///
    /// Нужен потому, что файла Split.mp3 в проекте нет: AudioSetupTool ищет клип по имени
    /// в Assets/Audio/Sounds и, не найдя, молча оставляет _splitClip пустым. В итоге
    /// AudioClipLibrary.Split был null, а сервис на null-клипе просто выходит без звука.
    /// Пока файла нет, клип собирается кодом — так же, как SliderPlip для слайдера.
    ///
    /// Когда Split.mp3 появится и Tools > CubeSmasher > Setup Audio пропишет его в Bootstrapper,
    /// использоваться будет файл, а этот класс останется страховкой от тишины.
    /// </summary>
    public static class SplitCrunch
    {
        private const int SampleRate = 44100;
        private const float Duration = 0.22f;

        public static AudioClip CreateClip()
        {
            int samples = Mathf.CeilToInt(SampleRate * Duration);
            var data = new float[samples];

            // Фиксированное зерно: звук должен быть одинаковым от запуска к запуску,
            // иначе он "прыгает" и кажется случайным глюком.
            var noise = new System.Random(12345);

            float lowState = 0f;
            float thumpPhase = 0f;
            const float thumpFrequency = 780f;
            const float thumpDuration = 0.05f;

            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)SampleRate;

                // Белый шум — основа хруста.
                float white = (float)(noise.NextDouble() * 2.0 - 1.0);

                // Однополюсный фильтр с плавающим срезом: на старте ярко, к концу глухо.
                // Именно это отличает "треснуло" от "зашипело".
                float lowpass = Mathf.Lerp(0.85f, 0.22f, t / Duration);
                lowState += (white - lowState) * lowpass;

                // Общая огибающая: быстрое затухание, иначе звук тянется и превращается в шум ветра.
                float envelope = Mathf.Exp(-t * 22f);

                // Три микровсплеска в начале — ощущение, что треснуло в нескольких местах сразу.
                float crackle = 0f;
                for (int c = 0; c < 3; c++)
                {
                    float start = c * 0.012f;
                    if (t < start || t >= start + 0.01f) continue;

                    float local = (t - start) / 0.01f;
                    crackle += Mathf.Sin(Mathf.PI * local) * (0.6f - c * 0.15f);
                }

                float body = lowState * envelope * 0.9f;
                float transient = white * crackle * 0.5f;

                // Низкий "тук" — вес разломленной детали, без него звук получается невесомым.
                float thump = 0f;
                if (t < thumpDuration)
                {
                    thumpPhase += 2f * Mathf.PI * thumpFrequency / SampleRate;
                    thump = Mathf.Sin(thumpPhase) * (1f - t / thumpDuration) * 0.35f;
                }

                data[i] = Mathf.Clamp(body + transient + thump, -1f, 1f);
            }

            var clip = AudioClip.Create("SplitCrunch", samples, 1, SampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
