namespace Hedging.Domain.Risk;

/// <summary>Least-squares hedge weights and the remaining bucketed exposure.</summary>
public sealed record HedgeSolution(IReadOnlyList<double> Weights, IReadOnlyList<double> ResidualRisk, double InitialNorm, double ResidualNorm);

/// <summary>Minimizes squared bucketed DV01 using pivoted, reorthogonalized QR rather than normal equations.</summary>
public static class HedgeOptimizer
{
    private const double RelativeRankTolerance = 1e-10;

    /// <summary>Solves min ||portfolioRisk + hedgeRisk * weights||₂; columns represent unit hedge instruments.</summary>
    public static HedgeSolution Solve(IReadOnlyList<double> portfolioRisk, double[,] hedgeRisk)
    {
        ArgumentNullException.ThrowIfNull(portfolioRisk);
        ArgumentNullException.ThrowIfNull(hedgeRisk);
        var rows = hedgeRisk.GetLength(0);
        var columns = hedgeRisk.GetLength(1);
        if (rows != portfolioRisk.Count || columns == 0 || columns > rows || portfolioRisk.Any(value => !double.IsFinite(value)))
            throw new ArgumentException("Hedge matrix must have one row per finite risk bucket and no more columns than rows.");
        var work = (double[,])hedgeRisk.Clone();
        var q = new double[rows, columns];
        var r = new double[columns, columns];
        var order = Enumerable.Range(0, columns).ToArray();
        var projected = new double[columns];
        for (var row = 0; row < rows; row++)
            for (var column = 0; column < columns; column++)
                if (!double.IsFinite(work[row, column])) throw new ArgumentException("Hedge sensitivities must be finite.");

        double ColumnNorm(int column)
        {
            var sum = 0.0;
            for (var row = 0; row < rows; row++) sum += work[row, column] * work[row, column];
            return Math.Sqrt(sum);
        }
        var scale = Enumerable.Range(0, columns).Max(ColumnNorm);
        if (!double.IsFinite(scale) || scale == 0) throw new ArgumentException("Hedge instruments have no usable sensitivity.");
        for (var step = 0; step < columns; step++)
        {
            var pivot = step;
            for (var candidate = step + 1; candidate < columns; candidate++)
                if (ColumnNorm(candidate) > ColumnNorm(pivot)) pivot = candidate;
            if (pivot != step)
            {
                for (var row = 0; row < rows; row++) (work[row, step], work[row, pivot]) = (work[row, pivot], work[row, step]);
                for (var row = 0; row < step; row++) (r[row, step], r[row, pivot]) = (r[row, pivot], r[row, step]);
                (order[step], order[pivot]) = (order[pivot], order[step]);
            }
            var norm = ColumnNorm(step);
            if (norm <= scale * RelativeRankTolerance)
                throw new ArgumentException("Hedge instruments are numerically dependent; choose distinct, independent tenors.");
            r[step, step] = norm;
            for (var row = 0; row < rows; row++)
            {
                q[row, step] = work[row, step] / norm;
                projected[step] -= q[row, step] * portfolioRisk[row];
            }
            for (var column = step + 1; column < columns; column++)
            {
                // A second orthogonalization pass reduces loss of orthogonality for correlated swap columns.
                for (var pass = 0; pass < 2; pass++)
                {
                    var projection = 0.0;
                    for (var row = 0; row < rows; row++) projection += q[row, step] * work[row, column];
                    r[step, column] += projection;
                    for (var row = 0; row < rows; row++) work[row, column] -= projection * q[row, step];
                }
            }
        }
        var permutedWeights = new double[columns];
        for (var row = columns - 1; row >= 0; row--)
        {
            var value = projected[row];
            for (var column = row + 1; column < columns; column++) value -= r[row, column] * permutedWeights[column];
            permutedWeights[row] = value / r[row, row];
        }
        var weights = new double[columns];
        for (var column = 0; column < columns; column++) weights[order[column]] = permutedWeights[column];
        var residual = portfolioRisk.ToArray();
        for (var row = 0; row < rows; row++)
            for (var column = 0; column < columns; column++) residual[row] += hedgeRisk[row, column] * weights[column];
        return new(Array.AsReadOnly(weights), Array.AsReadOnly(residual),
            Math.Sqrt(portfolioRisk.Sum(value => value * value)), Math.Sqrt(residual.Sum(value => value * value)));
    }
}
