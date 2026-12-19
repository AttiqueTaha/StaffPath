namespace TalentMatch.Infrastructure.Persistence;

// Embeddings are stored as BLOBs and compared in-process with cosine similarity. No vector
// extension: this is the whole retrieval mechanism laid bare.
public static class VectorMath
{
    public static double CosineSimilarity(float[] a, float[] b)
    {
        // Different embedding models produce different vector lengths, so changing
        // Chat:EmbeddingModel leaves older chunks at the old dimension. Scoring those as 0 makes
        // them never match instead of failing every search. Re-upload to fix.
        if (a.Length != b.Length) return 0;

        double dot = 0, normA = 0, normB = 0;
        for (var i = 0; i < a.Length; i++)
        {
            dot += a[i] * b[i];
            normA += a[i] * a[i];
            normB += b[i] * b[i];
        }

        return normA == 0 || normB == 0 ? 0 : dot / (Math.Sqrt(normA) * Math.Sqrt(normB));
    }

    public static byte[] ToBytes(float[] floats)
    {
        var bytes = new byte[floats.Length * sizeof(float)];
        Buffer.BlockCopy(floats, 0, bytes, 0, bytes.Length);
        return bytes;
    }

    public static float[] FromBytes(byte[] bytes)
    {
        var floats = new float[bytes.Length / sizeof(float)];
        Buffer.BlockCopy(bytes, 0, floats, 0, bytes.Length);
        return floats;
    }
}
