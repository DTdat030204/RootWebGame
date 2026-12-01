namespace Root.Core.Rules;

/// <summary>Root dùng 2 xúc xắc 12 mặt có giá trị 0..3. Tách interface để test xác định được.</summary>
public interface IDiceRoller
{
    (int A, int B) Roll();
}

public sealed class RandomDiceRoller(int? seed = null) : IDiceRoller
{
    private readonly Random _rng = seed.HasValue ? new Random(seed.Value) : new Random();
    private static readonly int[] Faces = { 0, 0, 0, 1, 1, 1, 2, 2, 2, 3, 3, 3 };

    public (int A, int B) Roll() => (Faces[_rng.Next(12)], Faces[_rng.Next(12)]);
}

/// <summary>Xúc xắc cố định — dùng cho unit test.</summary>
public sealed class FixedDiceRoller(params (int A, int B)[] rolls) : IDiceRoller
{
    private int _i;
    public (int A, int B) Roll() => rolls[_i++ % rolls.Length];
}
