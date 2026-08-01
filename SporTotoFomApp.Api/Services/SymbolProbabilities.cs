namespace SporTotoFomApp.Api.Services;

public readonly struct SymbolProbabilities
{
    public SymbolProbabilities(double one, double draw, double two)
    {
        One = one;
        Draw = draw;
        Two = two;
    }

    public double One { get; }
    public double Draw { get; }
    public double Two { get; }

    public static SymbolProbabilities Default => new(0.46, 0.28, 0.26);

    public static SymbolProbabilities FromCounts(double one, double draw, double two)
    {
        return Normalize(one, draw, two);
    }

    public static SymbolProbabilities Normalize(double one, double draw, double two)
    {
        var sum = one + draw + two;
        if (sum <= 0)
        {
            return Default;
        }

        return new SymbolProbabilities(one / sum, draw / sum, two / sum);
    }
}
