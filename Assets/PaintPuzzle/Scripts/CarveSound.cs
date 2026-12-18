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
        AudioClip[] notes, comboNotes, drops;
        AudioClip bristles;
        float lastPaint, phraseStart, wetGain;
        int pulse;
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
        // Rounded attack with a short upward pitch glide. The quieter second
        // partial gives the bubbles some presence on small phone speakers.
        static AudioClip Bubble(float hz)
        {
            var data = new float[Rate / 7];
            float phase = 0;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate;
                phase += Board.Tau * hz * (1 - .55f * Exp(-85*t)) / Rate;
                float env = SmoothStep(0, 1, t / .005f) * Exp(-40*t);
                data[i] = .21f * env * (Sin(phase) + .18f * Sin(phase*2) * Exp(-62*t));
            }
            return Clip("Ink " + hz, data);
        }

        static AudioClip BrushLoop()
        {
            var random = new System.Random(71);
            var data = new float[Rate * 2];
            const int blend = Rate / 10;
            float lo = 0, hi = 0, grain = 0;
            for (int i = 0; i < data.Length + blend; i++)
            {
                float n = (float)random.NextDouble() * 2 - 1;
                lo += .038f * (n - lo);
                hi += .16f * (n - hi);
                grain += .002f * (Abs(n) - .5f - grain);
                float sample = (hi - lo) * (.21f + 2.5f * grain) + .21f * lo;
                if (i < data.Length) data[i] = sample;
                else
                {
                    int j = i - data.Length;
                    data[j] = SmoothStep(sample, data[j], j / (float)blend);
                }
            }
            return Clip("Wet brush", data);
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
            rub.loop = true;
            rub.volume = 0;
            rub.clip = bristles = BrushLoop();
            drops = System.Array.ConvertAll(new float[] { 294, 330, 349, 392, 440, 494, 523, 587 }, Bubble);
            strike = Steel(); thud = Tone(187, 71, .1f, .08f);
            pop = Tone(535, 775, .115f, .118f); chime = Tone(1140, 1350, .16f, .055f);
            grain = Tone(305, 147, .041f, .039f);
            notes = System.Array.ConvertAll(new float[] { 392, 494, 587, 784 }, f => Tone(f, f, .82f, .105f));
            // Pentatonic climb. Keep a separate clip per step so overlapping notes
            // retain their pitch even when several cutters finish on the same frame.
            comboNotes = System.Array.ConvertAll(new[] { 0, 4, 7, 9, 12, 14, 16, 19, 21, 24 },
                semitone =>
                {
                    float hz = 294 * Pow(2, semitone / 12f);
                    return Tone(hz, hz, .48f, .115f);
                });
        }
        public void ResetSounds()
        {
            lastPaint = -1;
            rub.volume = 0;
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
        public void Brush(bool moving)
        {
            if (Muted) return;
            bool painting = Time.unscaledTime - lastPaint < .085f;
            float target = moving ? (painting ? wetGain : .19f) : 0;
            rub.volume = MoveTowards(rub.volume, target, Time.unscaledDeltaTime * (moving ? 8 : 5));
            if (rub.volume > 0 && !rub.isPlaying) rub.Play();
            else if (rub.volume <= 0 && rub.isPlaying) rub.Stop();
        }

        public void Paint(int fresh)
        {
            if (Muted || fresh <= 0) return;
            float now = Time.unscaledTime;
            if (now - lastPaint > .19f)
            {
                phraseStart = now;
                pulse = 0;
            }
            lastPaint = now;
            float pressure = Clamp01(fresh / Max(1, Time.unscaledDeltaTime * 720));
            wetGain = .35f + .23f * pressure;
            if (now < nextPaint) return;
            // A single phrase across all rollers. Limit the density even on
            // boards where several blades uncover dozens of cells per frame.
            int step = Min(drops.Length - 1, (int)((now - phraseStart) * 4));
            if (pulse % 4 == 3) step = Max(0, step - 1);
            else if (pulse % 5 == 1) step = Min(drops.Length - 1, step + 1);
            float accent = pulse % 3 == 1 ? .72f : 1;
            nextPaint = now + Lerp(.098f, .07f, pressure) + (pulse++ % 3 == 1 ? .022f : 0);
            effects.PlayOneShot(drops[step], accent * (.57f + .29f * pressure));
            if (PaintClip) effects.PlayOneShot(PaintClip, accent * (.08f + .055f * pressure));
        }

        public void Complete(int count, bool won)
        {
            if (Muted) return;
            float now = Time.unscaledTime;
            float start = Max(now, nextNoteAt);
            nextNoteAt = start + .085f;
            StartCoroutine(PlayFinish(count, won, start));
        }
        IEnumerator PlayFinish(int count, bool won, float start)
        {
            while (Time.unscaledTime < start) yield return null;
            effects.PlayOneShot(pop, count == 1 ? .85f : .38f);
            effects.PlayOneShot(comboNotes[Min(count, comboNotes.Length) - 1]);
            if (!won) yield break;
            // Follow the crest from the centre of the board to its rim.
            float at = start + .22f;
            foreach (var note in notes)
            {
                while (Time.unscaledTime < at) yield return null;
                effects.PlayOneShot(note);
                at += .155f;
            }
        }

        void OnDestroy()
        {
            Destroy(strike); Destroy(thud); Destroy(pop); Destroy(chime); Destroy(grain);
            Destroy(ice); Destroy(bristles);
            foreach (var clip in notes) Destroy(clip);
            foreach (var clip in comboNotes) Destroy(clip);
            foreach (var clip in drops) Destroy(clip);
        }
    }
}
