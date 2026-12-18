using System.Collections;
using UnityEngine;
using static UnityEngine.Mathf;

namespace RotateCarve
{
    // Procedural equivalents of the prototype's Web Audio envelopes.
    public sealed class CarveSound : MonoBehaviour
    {
        const int Rate = 44100;
        AudioSource effects, metal, rub;
        AudioClip strike, thud, pop, chime, grain, ice;
        AudioClip[] notes, comboNotes;
        float nextNoteAt;
        public bool Muted { get; private set; }
        public AudioClip PaintClip;
        float nextPaint;
        AudioSource Source()
        {
            var s = gameObject.AddComponent<AudioSource>();
            s.playOnAwake = false; s.spatialBlend = 0;
            return s;
        }
        static AudioClip Clip(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }
        static AudioClip Tone(float start, float end, float duration, float volume)
        {
            float phase = 0;
            var samples = new float[(int)(duration * Rate)];
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / Rate;
                phase += Board.Tau * start * Pow(end / start, t / duration) / Rate;
                samples[i] = Sin(phase) * volume * Min(1, t / .006f) * Exp(-Max(0, t - .006f) * 7 / duration);
            }
            return Clip("Tone " + start, samples);
        }
        static AudioClip Steel()
        {
            (float hz, float gain, float decay)[] modes ={
                (429,.13f,.029f),(977,.14f,.064f),(1512,.135f,.074f),(1566,.095f,.057f),
                (2617,.082f,.045f),(3613,.076f,.035f),(4830,.05f,.017f),(6490,.038f,.011f)};
            float previous = 0;
            var samples = new float[(int)(Rate * .43f)];
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / Rate, n = Random.value * 2 - 1;
                float v = (n - previous * .65f) * (.18f * Exp(-t / .0032f) + .054f * Exp(-Abs(t - .008f) / .002f));
                previous = n;
                foreach (var m in modes) v += m.gain * Sin(Board.Tau * m.hz * t) * Exp(-t / m.decay);
                samples[i] = v * Min(1, t / .0004f) * Min(1, (samples.Length - i) / 250f);
            }
            return Clip("Steel", samples);
        }
        static AudioClip IceCrack()
        {
            var random = new System.Random(42);
            var samples = new float[Rate / 2];
            for (int i = 0; i < 10; i++)
            {
                int start = i == 0 ? 0 : random.Next(Rate / 5);
                float hz = random.Next(1900, 6000);
                for (int j = start; j < samples.Length; j++)
                {
                    float t = (j - start) / (float)Rate;
                    samples[j] += .052f * Sin(Board.Tau * hz * t) * Exp(-29 * t)
                        + (float)(random.NextDouble() - .5) * (i == 0 ? .75f : .22f) * Exp(-145 * t);
                }
            }
            return Clip("Ice crack", samples);
        }
        public void BreakIce()
        {
            if (Muted) return;
            if (!ice) ice = IceCrack();
            effects.PlayOneShot(ice);
        }
        void Awake()
        {
            effects = Source(); metal = Source(); rub = Source();
            strike = Steel(); thud = Tone(187, 71, .1f, .08f);
            pop = Tone(535, 775, .115f, .118f); chime = Tone(1140, 1350, .16f, .055f);
            grain = Tone(305, 147, .041f, .039f);
            notes = System.Array.ConvertAll(new float[] { 523, 659, 784, 1046 }, f => Tone(f, f, .38f, .052f));
            // Pentatonic climb. Keep a separate clip per step so overlapping notes
            // retain their pitch even when several cutters finish on the same frame.
            comboNotes = System.Array.ConvertAll(new[] { 0, 4, 7, 9, 12, 14, 16, 19, 21, 24, 26, 28, 31, 33 },
                semitone =>
                {
                    float hz = 392 * Pow(2, semitone / 12f);
                    return Tone(hz, hz, .48f, .115f);
                });
        }
        public void ResetSounds()
        {
            nextNoteAt = 0;
            StopAllCoroutines(); metal.Stop(); effects.Stop(); rub.Stop(); nextPaint = 0;
        }
        public void Toggle()
        {
            Muted = !Muted;
            ResetSounds();
            if (!Muted) effects.PlayOneShot(pop, .65f);
        }
        public void OnImpact(Board board, int i, int j, float delta)
        {
            if (Muted) return;
            if (j < 0) { effects.PlayOneShot(thud); return; }
            metal.pitch = Clamp(1 + (150 - board.Arms[i].Radius - board.Arms[j].Radius) * .004f, .92f, 1.14f) + Random.Range(-.0125f, .0125f);
            metal.PlayOneShot(strike, .7f + Clamp01(Abs(delta) * 6) * .25f);
        }
        float lastClick = -1;
        public void Click()
        {
            if (Muted || Time.unscaledTime - lastClick < .046f) return;
            lastClick = Time.unscaledTime;
            effects.PlayOneShot(strike, .13f);
            effects.PlayOneShot(grain, .7f);
        }
        public void Key() { if (!Muted) effects.PlayOneShot(notes[2], 1.4f); }
        public void Gate(bool open)
        {
            if (Muted) return;
            effects.PlayOneShot(strike, .46f);
            effects.PlayOneShot(open ? chime : thud, 1.35f);
        }
        public void Paint(int fresh)
        {
            if (Muted || fresh <= 0 || !PaintClip || Time.unscaledTime < nextPaint) return;
            nextPaint = Time.unscaledTime + .062f;
            rub.pitch = Random.Range(.94f, 1.17f);
            rub.PlayOneShot(PaintClip, Min(.55f, .21f + fresh * .018f));
        }
        public void Complete(int count, bool won)
        {
            if (Muted) return;
            float now = Time.unscaledTime;
            float start = Max(now, nextNoteAt);
            nextNoteAt = start + .085f;
            StartCoroutine(PlayFinish(count, won, start - now));
        }
        IEnumerator PlayFinish(int count, bool won, float delay)
        {
            if (delay > 0) yield return new WaitForSecondsRealtime(delay);
            effects.PlayOneShot(pop, count == 1 ? .85f : .38f);
            effects.PlayOneShot(comboNotes[Min(count, comboNotes.Length) - 1]);
            if (!won) yield break;
            yield return new WaitForSecondsRealtime(.22f);
            foreach (var note in notes)
            {
                yield return new WaitForSecondsRealtime(.1f);
                effects.PlayOneShot(note);
            }
        }
    }
}
