using System;
using Microsoft.Xna.Framework.Audio;
using NVorbis;

namespace Sexy
{
    /// <summary>
    /// Music player implementation on top of NVorbis and DynamicSoundEffectInstance.
    /// Refills from MonoGame's BufferNeeded callback on the game thread. OpenAL's managed
    /// buffer queue is also drained on that thread and cannot be accessed concurrently.
    /// </summary>
    public class VorbisMusicPlayer : MusicPlayer, IDisposable
    {
        internal sealed class VorbisTrack : IDisposable
        {
            public string Path;
            public VorbisReader Reader;
            public DynamicSoundEffectInstance Instance;
            public bool Loop;
            public bool Finished;
            public float[] FloatBuffer;

            public VorbisTrack(string path)
            {
                Path = path;
            }

            public bool EnsureLoaded()
            {
                if (Reader != null && Instance != null && !Instance.IsDisposed)
                {
                    return true;
                }
                try
                {
                    if (Reader == null)
                    {
                        Reader = new VorbisReader(ContentFS.OpenResolved(Path), true);
                    }
                    if (Instance == null || Instance.IsDisposed)
                    {
                        var channels = Reader.Channels == 2 ? AudioChannels.Stereo : AudioChannels.Mono;
                        Instance = new DynamicSoundEffectInstance(Reader.SampleRate, channels);
                    }
                    if (FloatBuffer == null)
                    {
                        // 4096 samples per channel = ~85-93ms of audio per buffer
                        int bufferSamples = Reader.Channels * 4096;
                        FloatBuffer = new float[bufferSamples];
                    }
                    return true;
                }
                catch (Exception e)
                {
                    Debug.OutputDebug("VorbisTrack load failed: " + Path + " " + e.Message);
                    Dispose();
                    return false;
                }
            }

            public void Dispose()
            {
                if (Instance != null)
                {
                    try
                    {
                        if (!Instance.IsDisposed)
                        {
                            Instance.Stop();
                            Instance.Dispose();
                        }
                    }
                    catch { }
                    Instance = null;
                }
                if (Reader != null)
                {
                    try { Reader.Dispose(); } catch { }
                    Reader = null;
                }
                FloatBuffer = null;
            }
        }

        private const int TARGET_BUFFER_COUNT = 8; // ~750ms of queued audio headroom
        private VorbisTrack mCurrent;
        private float mVolume = 1f;

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            Stop();
        }

        public override object Open(string theFullPath)
        {
            // theFullPath comes from ContentFS.Resolve, so the file exists (possibly only inside the APK).
            if (string.IsNullOrEmpty(theFullPath))
            {
                return null;
            }
            var track = new VorbisTrack(theFullPath);
            if (!track.EnsureLoaded())
            {
                return null;
            }
            return track;
        }

        public override void Preload(object theTrack)
        {
            if (theTrack is VorbisTrack track)
            {
                track.EnsureLoaded();
            }
        }

        private static void SeekToStart(VorbisReader reader)
        {
            try
            {
                if (reader != null && reader.SamplePosition != 0)
                {
                    reader.SamplePosition = 0;
                }
            }
            catch
            {
                // Ignore seek error if reader is already at start or seeking is not supported
            }
        }

        public override void Play(object theTrack, bool loop)
        {
            if (!(theTrack is VorbisTrack track))
            {
                return;
            }

            if (mCurrent != null && mCurrent != track)
            {
                Stop();
            }

            if (!track.EnsureLoaded())
            {
                return;
            }

            mCurrent = track;
            track.Loop = loop;
            track.Instance.Pitch = 0f;
            track.Finished = false;
            SeekToStart(track.Reader);

            if (track.Instance.State != SoundState.Stopped)
            {
                track.Instance.Stop();
            }

            track.Instance.BufferNeeded -= OnBufferNeeded;
            track.Instance.BufferNeeded += OnBufferNeeded;

            FillBuffers(track);
            track.Instance.Volume = mVolume;
            track.Instance.Play();
        }

        private void OnBufferNeeded(object sender, EventArgs e)
        {
            VorbisTrack track = mCurrent;
            if (track != null && ReferenceEquals(sender, track.Instance))
            {
                FillBuffers(track);
            }
        }

        private static void FillBuffers(VorbisTrack track)
        {
            if (track.Instance == null || track.Instance.IsDisposed || track.Reader == null)
            {
                return;
            }

            while (track.Instance.PendingBufferCount < TARGET_BUFFER_COUNT && !track.Finished)
            {
                int totalRead = 0;
                while (totalRead < track.FloatBuffer.Length)
                {
                    int read = track.Reader.ReadSamples(track.FloatBuffer, totalRead, track.FloatBuffer.Length - totalRead);
                    if (read == 0)
                    {
                        if (track.Loop)
                        {
                            SeekToStart(track.Reader);
                            int loopedRead = track.Reader.ReadSamples(track.FloatBuffer, totalRead, track.FloatBuffer.Length - totalRead);
                            if (loopedRead == 0)
                            {
                                track.Finished = true;
                                break;
                            }
                            totalRead += loopedRead;
                        }
                        else
                        {
                            track.Finished = true;
                            break;
                        }
                    }
                    else
                    {
                        totalRead += read;
                    }
                }

                if (totalRead > 0)
                {
                    // Allocate a fresh byte array per buffer submission to prevent driver buffer corruption
                    byte[] pcmBuffer = new byte[totalRead * 2];
                    for (int i = 0; i < totalRead; i++)
                    {
                        short pcm = (short)Math.Clamp((int)(track.FloatBuffer[i] * 32767f), -32768, 32767);
                        pcmBuffer[i * 2] = (byte)(pcm & 0xFF);
                        pcmBuffer[i * 2 + 1] = (byte)(pcm >> 8);
                    }
                    track.Instance.SubmitBuffer(pcmBuffer, 0, totalRead * 2);
                }
            }
        }

        public override void Stop()
        {
            if (mCurrent == null)
            {
                return;
            }
            if (mCurrent.Instance != null && !mCurrent.Instance.IsDisposed)
            {
                mCurrent.Instance.BufferNeeded -= OnBufferNeeded;
                mCurrent.Instance.Stop();
            }
            SeekToStart(mCurrent.Reader);
            mCurrent = null;
        }

        public override void Pause()
        {
            if (mCurrent?.Instance != null && !mCurrent.Instance.IsDisposed && mCurrent.Instance.State == SoundState.Playing)
            {
                mCurrent.Instance.Pause();
            }
        }

        public override void Resume()
        {
            if (mCurrent?.Instance != null && !mCurrent.Instance.IsDisposed && mCurrent.Instance.State == SoundState.Paused)
            {
                mCurrent.Instance.Resume();
            }
        }

        public override void SetVolume(float theVolume)
        {
            mVolume = Math.Clamp(theVolume, 0f, 1f);
            if (mCurrent?.Instance != null && !mCurrent.Instance.IsDisposed)
            {
                mCurrent.Instance.Volume = mVolume;
            }
        }

        public override bool IsStopped()
        {
            if (mCurrent?.Instance == null || mCurrent.Instance.IsDisposed)
            {
                return true;
            }
            return mCurrent.Instance.PendingBufferCount == 0 &&
                (mCurrent.Finished || mCurrent.Instance.State == SoundState.Stopped);
        }

        public override void Close(object theTrack)
        {
            if (theTrack is VorbisTrack track)
            {
                if (mCurrent == track)
                {
                    Stop();
                }
                track.Dispose();
            }
        }
    }
}
