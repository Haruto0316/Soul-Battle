using UnityEngine;

namespace Soul
{
    // Locally generated tones and percussion. No streaming or external recordings.
    sealed class CourseSound
    {
        const int Rate = 22050;
        readonly AudioSource music, fx;
        readonly AudioClip loop, step, jump, hit, finish, block;
        Motor previous;
        byte last;
        int foot;
        bool grounded;

        public CourseSound(GameObject root)
        {
            music = root.AddComponent<AudioSource>();
            fx = root.AddComponent<AudioSource>();
            fx.playOnAwake = music.playOnAwake = false;
            loop = Make("Breakwater",Theme());
            music.clip = loop;
            music.loop = true;
            music.volume = .19f;
            step = Pulse("Step",105,61,.09f,.67f);
            jump = Pulse("Takeoff",186,435,.16f,.28f);
            hit = Pulse("Contact",880,484,.09f,.25f);
            finish = Pulse("Elimination",523,1046,.24f,.06f);
            block = Pulse("Guard",452,260,.14f,.18f);
        }

        static AudioClip Make(string name,float[] data)
        {
            var clip = AudioClip.Create(name,data.Length,1,Rate,false);
            clip.SetData(data,0);
            return clip;
        }

        static AudioClip Pulse(string name,float low,float high,float seconds,float noise)
        {
            var data = new float[(int)(Rate*seconds)];
            var random = new System.Random(76);
            for (int i=0; i<data.Length; i++)
            {
                float t = (float)i/data.Length;
                float tone = Mathf.Sin(Mathf.PI*2*i/Rate*(low+.5f*t*(high-low)));
                float grit = (float)random.NextDouble()*2-1;
                data[i] = Mathf.Lerp(tone,grit,noise)*Mathf.Min(1,t*40)*(1-t)*(1-t);
            }
            return Make(name,data);
        }

        internal static float[] Theme()
        {
            // Eight bars of bass, broken chords and an answering bell motif.
            const int tick = Rate/4;
            float[] data = new float[64*tick];
            int[] bass = { 38,34,41,36,38,34,41,36 };
            int[] melody = { 74,69,72,77, 74,65,69,72, 72,69,76,77, 67,72,76,67,
                74,77,81,79, 77,74,69,65, 72,69,65,72, 76,79,72,67 };
            void Note(int start,int count,int key,float volume)
            {
                float rate = 440*Mathf.Pow(2,(key-69)/12f)*2*Mathf.PI/Rate;
                for (int i=0; i<count*tick; i++)
                {
                    float t = (float)i/(count*tick);
                    float amp = Mathf.Min(1,i/320f)*(1-t)*(1-t)*volume;
                    data[(start*tick+i)%data.Length] += amp*(Mathf.Sin(rate*i)+.19f*Mathf.Sin(rate*2*i));
                }
            }
            for (int i=0;i<bass.Length;i++)
            {
                Note(i*8,9,bass[i],.35f);
                Note(i*8+3,5,bass[i]+12,.14f);
                for (int n=0; n<4; n++) Note(i*8+2*n,5,melody[i*4+n],n==0 ? .32f : .18f);
            }
            return data;
        }

        public void Tick(Trial game,bool playMusic)
        {
            if (playMusic && !music.isPlaying) music.Play();
            if (!playMusic && music.isPlaying) music.Stop();
            var motor = game.Player;
            int stride = Mathf.FloorToInt((float)motor.Stride/Mathf.PI);
            if (previous == motor && !game.Paused && !game.Body.Out)
            {
                if (grounded && !motor.Grounded && motor.Velocity.Y > 0) fx.PlayOneShot(jump,.12f);
                if (motor.Grounded && (!grounded || stride != foot)) fx.PlayOneShot(step,motor.Low ? .045f : .11f);
            }
            if (game.Impact != 0 && last != game.Impact)
            {
                var kind = (ImpactKind)(game.Impact & 7);
                fx.PlayOneShot(kind == ImpactKind.Guard ? block : kind == ImpactKind.Elimination ? finish : hit,.13f);
            }
            last = game.Impact;
            foot = stride;
            grounded = motor.Grounded;
            previous = motor;
        }

        public void Dispose()
        {
            foreach (var clip in new[]{ loop, step, jump, hit, finish, block }) Object.Destroy(clip);
        }
    }
}
