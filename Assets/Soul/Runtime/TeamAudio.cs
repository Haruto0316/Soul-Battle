using System;
using UnityEngine;
using UnityEngine.InputSystem;
using static Soul.RoomSession;

namespace Soul
{
    // Voice is transient. Only a user-selected mode may open the default device.
    sealed class TeamAudio : IDisposable
    {
        readonly GameObject root;
        readonly RoomSession room;
        readonly Speaker[] speakers = new Speaker[RoomWire.Capacity];
        readonly byte[] frame = new byte[Frame];
        AudioClip mic;
        float[] samples;
        int cursor;
        CityMatch current;

        internal static byte Encode(float x) => (byte)(128 + Mathf.RoundToInt(
            Mathf.Sign(x)*127*Mathf.Sqrt(Mathf.Clamp01(Mathf.Abs(x)))));
        internal static float Decode(byte x)
        {
            float value = (x-128)/127f;
            return value * Math.Abs(value);
        }

        // Audio thread consumes a bounded queue. Drop stale speech rather than accumulating lag.
        sealed class Speaker
        {
            readonly float[] queue = new float[Frame*12];
            int head, count;
            readonly AudioSource source;
            readonly AudioClip clip;

            internal Speaker(GameObject root, int volume)
            {
                source = root.AddComponent<AudioSource>();
                source.playOnAwake = false;
                Volume(volume);
                source.loop = true;
                clip = AudioClip.Create("Team audio", SampleRate, 1, SampleRate, true, Read);
                source.clip = clip;
                source.Play();
            }

            internal void Push(byte[] input)
            {
                lock (queue)
                {
                    if (count + input.Length > queue.Length) count = 0;
                    foreach (byte x in input) queue[(head + count++) % queue.Length] = Decode(x);
                }
            }

            void Read(float[] output)
            {
                lock (queue)
                {
                    int n = Math.Min(count, output.Length);
                    for (int i = 0; i < n; i++) output[i] = queue[(head+i)%queue.Length];
                    head = (head+n)%queue.Length;
                    count -= n;
                    Array.Clear(output,n,output.Length-n);
                }
            }

            internal void Volume(int percent) => source.volume = percent*.01f;
            internal void Close()
            {
                source.Stop();
                UnityEngine.Object.Destroy(source);
                UnityEngine.Object.Destroy(clip);
            }
        }

        internal TeamAudio(GameObject root, RoomSession room)
        {
            this.root = root;
            this.room = room;
            room.AudioFrame += Play;
        }

        void Play(int seat, byte[] bytes)
        {
            (speakers[seat] ??= new Speaker(root,room.Volume[seat])).Push(bytes);
        }

        void CloseMic()
        {
            if (mic == null) return;
            Microphone.End(null);
            UnityEngine.Object.Destroy(mic);
            mic = null;
        }

        void Clear()
        {
            CloseMic();
            for (int i = 0; i < speakers.Length; i++)
            {
                speakers[i]?.Close();
                speakers[i] = null;
            }
        }

        public void Dispose()
        {
            room.AudioFrame -= Play;
            Clear();
        }

        internal void Update(bool paused)
        {
            var next = room.Reconnecting || room.Match?.Finished != false ? null : room.Match;
            if (current != next) { Clear(); current = next; }
            if (current == null || room.Solo) return;
            for (int i = 0; i < speakers.Length; i++)
            {
                if (speakers[i] == null) continue;
                if (room.Volume[i] == 0 || room.Muted[i] || room.Blocked(i) || !room.Allies(room.Self,i))
                {
                    speakers[i].Close();
                    speakers[i] = null;
                }
                else speakers[i].Volume(room.Volume[i]);
            }
            if (paused || !Application.isFocused || room.MicrophoneMode == Mic.Off || !room.HasTeammate ||
                (room.MicrophoneMode == Mic.Push && Keyboard.current?.vKey.isPressed != true))
            {
                CloseMic();
                return;
            }
            if (mic == null)
            {
                try
                {
                    if (Microphone.devices.Length != 0) mic = Microphone.Start(null,true,1,SampleRate);
                    if (mic == null || mic.frequency != SampleRate) throw new InvalidOperationException();
                    samples = new float[Frame*mic.channels];
                    cursor = 0;
                }
                catch (Exception)
                {
                    CloseMic();
                    room.MicrophoneMode = Mic.Off;
                    room.VoiceStatus = "マイクを使用できません。入力機器とアクセス許可を確認してください。";
                    return;
                }
            }
            int end = Microphone.GetPosition(null);
            if (end < 0) { CloseMic(); return; }
            int frames = ((end-cursor+mic.samples)%mic.samples)/Frame;
            if (frames > 5) { cursor = (end+mic.samples-Frame)%mic.samples; frames = 1; }
            for (int n = 0; n < frames; n++)
            {
                if (!mic.GetData(samples, cursor)) { CloseMic(); return; }
                for (int i = 0; i < Frame; i++) frame[i] = Encode(samples[i*mic.channels]);
                room.Transmit(frame);
                cursor = (cursor+Frame)%mic.samples;
            }
        }
    }
}
