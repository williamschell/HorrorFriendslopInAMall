using UnityEngine;

// tiny voice compressor: IMA ADPCM, 4 bits per sample (4x smaller than 16-bit audio).
// every packet carries its own decoder state, so a lost packet never garbles the ones after it.
//
// packet layout: [predictor lo][predictor hi][step index][sample count lo][sample count hi][4-bit codes...]
public static class VoiceCodec
{
    public const int SampleRate = 16000;
    public const int FrameSamples = 640; // 40 ms per packet
    const int HeaderSize = 5;

    static readonly int[] IndexTable = { -1, -1, -1, -1, 2, 4, 6, 8, -1, -1, -1, -1, 2, 4, 6, 8 };
    static readonly int[] StepTable =
    {
        7, 8, 9, 10, 11, 12, 13, 14, 16, 17, 19, 21, 23, 25, 28, 31, 34, 37, 41, 45, 50, 55, 60, 66, 73, 80, 88, 97,
        107, 118, 130, 143, 157, 173, 190, 209, 230, 253, 279, 307, 337, 371, 408, 449, 494, 544, 598, 658, 724, 796,
        876, 963, 1060, 1166, 1282, 1411, 1552, 1707, 1878, 2066, 2272, 2499, 2749, 3024, 3327, 3660, 4026, 4428, 4871,
        5358, 5894, 6484, 7132, 7845, 8630, 9493, 10442, 11487, 12635, 13899, 15289, 16818, 18500, 20350, 22385, 24623,
        27086, 29794, 32767,
    };

    // encoder state carries over between packets so the audio stays smooth
    public class Encoder
    {
        public int predictor;
        public int index;
    }

    public static byte[] Encode(Encoder state, float[] samples, int count)
    {
        byte[] packet = new byte[HeaderSize + (count + 1) / 2];
        packet[0] = (byte)(state.predictor & 0xFF);
        packet[1] = (byte)((state.predictor >> 8) & 0xFF);
        packet[2] = (byte)state.index;
        packet[3] = (byte)(count & 0xFF);
        packet[4] = (byte)((count >> 8) & 0xFF);

        int predictor = state.predictor;
        int index = state.index;
        for (int i = 0; i < count; i++)
        {
            int sample = Mathf.Clamp(Mathf.RoundToInt(samples[i] * 32767f), -32768, 32767);
            int diff = sample - predictor;
            int code = 0;
            if (diff < 0) { code = 8; diff = -diff; }

            int step = StepTable[index];
            int vpdiff = step >> 3;
            if (diff >= step) { code |= 4; diff -= step; vpdiff += step; }
            step >>= 1;
            if (diff >= step) { code |= 2; diff -= step; vpdiff += step; }
            step >>= 1;
            if (diff >= step) { code |= 1; vpdiff += step; }

            predictor += (code & 8) != 0 ? -vpdiff : vpdiff;
            predictor = Mathf.Clamp(predictor, -32768, 32767);
            index = Mathf.Clamp(index + IndexTable[code], 0, 88);

            int b = HeaderSize + i / 2;
            if ((i & 1) == 0) packet[b] = (byte)code;
            else packet[b] |= (byte)(code << 4);
        }

        state.predictor = predictor;
        state.index = index;
        return packet;
    }

    // returns how many samples were written into output (0 if the packet is bad)
    public static int Decode(byte[] packet, float[] output)
    {
        if (packet == null || packet.Length < HeaderSize) return 0;

        int predictor = (short)(packet[0] | (packet[1] << 8));
        int index = Mathf.Clamp(packet[2], 0, 88);
        int count = packet[3] | (packet[4] << 8);
        count = Mathf.Min(count, (packet.Length - HeaderSize) * 2, output.Length);

        for (int i = 0; i < count; i++)
        {
            int b = packet[HeaderSize + i / 2];
            int code = (i & 1) == 0 ? b & 0x0F : (b >> 4) & 0x0F;

            int step = StepTable[index];
            int vpdiff = step >> 3;
            if ((code & 4) != 0) vpdiff += step;
            if ((code & 2) != 0) vpdiff += step >> 1;
            if ((code & 1) != 0) vpdiff += step >> 2;

            predictor += (code & 8) != 0 ? -vpdiff : vpdiff;
            predictor = Mathf.Clamp(predictor, -32768, 32767);
            index = Mathf.Clamp(index + IndexTable[code], 0, 88);

            output[i] = predictor / 32768f;
        }
        return count;
    }
}
