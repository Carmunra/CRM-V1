namespace Renaissance.Api.Logistics;

public sealed record CubageEstimate(
    int Quantity,
    int UnitsPerBox,
    int EstimatedBoxes,
    decimal ExactBoxes,
    decimal SingleBoxVolumeM3,
    decimal TotalVolumeM3,
    decimal BoxGrossWeightKg,
    decimal TotalGrossWeightKg);

public static class CubageCalculator
{
    public static CubageEstimate Calculate(
        int quantity,
        int? unitsPerBox,
        decimal? boxLengthCm,
        decimal? boxWidthCm,
        decimal? boxHeightCm,
        decimal? boxGrossWeightKg)
    {
        if (quantity <= 0)
            throw new LogisticsValidationException("Informe uma quantidade inteira positiva para calcular a cubagem.");

        if (unitsPerBox is null or <= 0 ||
            boxLengthCm is null or <= 0 ||
            boxWidthCm is null or <= 0 ||
            boxHeightCm is null or <= 0 ||
            boxGrossWeightKg is null or <= 0)
        {
            throw new LogisticsValidationException(
                "Cadastre unidades por caixa, dimensões da caixa (C x L x A em cm) e peso bruto da caixa (kg) para calcular a cubagem.");
        }

        var exactBoxes = Math.Round((decimal)quantity / unitsPerBox.Value, 2, MidpointRounding.AwayFromZero);
        var estimatedBoxes = (int)Math.Ceiling((decimal)quantity / unitsPerBox.Value);
        var rawSingleBoxVolumeM3 = (boxLengthCm.Value * boxWidthCm.Value * boxHeightCm.Value) / 1_000_000m;
        var singleBoxVolumeM3 = Math.Round(rawSingleBoxVolumeM3, 6, MidpointRounding.AwayFromZero);
        var totalVolumeM3 = Math.Round(estimatedBoxes * rawSingleBoxVolumeM3, 4, MidpointRounding.AwayFromZero);
        var totalGrossWeightKg = Math.Round(estimatedBoxes * boxGrossWeightKg.Value, 3, MidpointRounding.AwayFromZero);

        return new CubageEstimate(
            quantity,
            unitsPerBox.Value,
            estimatedBoxes,
            exactBoxes,
            singleBoxVolumeM3,
            totalVolumeM3,
            boxGrossWeightKg.Value,
            totalGrossWeightKg);
    }
}
