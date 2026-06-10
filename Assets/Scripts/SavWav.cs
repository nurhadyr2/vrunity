using System.IO;
using UnityEngine;

public class SavWav
{
    public static byte[] GetWav(AudioClip clip)
    {
        float[] samples = new float[clip.samples * clip.channels];
        clip.GetData(samples, 0);

        MemoryStream stream = new MemoryStream();
        BinaryWriter writer = new BinaryWriter(stream);

        int sampleCount = samples.Length;
        int frequency = clip.frequency;
        int channels = clip.channels;

        // WAV Header
        writer.Write(new char[4] { 'R', 'I', 'F', 'F' });
        writer.Write(36 + sampleCount * 2);
        writer.Write(new char[4] { 'W', 'A', 'V', 'E' });
        writer.Write(new char[4] { 'f', 'm', 't', ' ' });
        writer.Write(16);
        writer.Write((ushort)1);
        writer.Write((ushort)channels);
        writer.Write(frequency);
        writer.Write(frequency * channels * 2);
        writer.Write((ushort)(channels * 2));
        writer.Write((ushort)16);
        writer.Write(new char[4] { 'd', 'a', 't', 'a' });
        writer.Write(sampleCount * 2);

        // Audio Data
        foreach (float sample in samples)
        {
            short s = (short)(sample * 32767f);
            writer.Write(s);
        }

        return stream.ToArray();
    }
}