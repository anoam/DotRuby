using DotRuby.Interpreter;

namespace DotRuby.Optimizer;

public sealed class PlanOptimizer : IPlanOptimizer
{
    // This is the version this implementation targets. Update it after adapting
    // the optimizer to a new contract, even when rebuilding against a newer host.
    public int ContractVersion => 3;

    public ExecutionPlan Optimize(ExecutionPlan plan)
    {
        // TODO: Eliminate the first store in a = 1; a = 2 if the slot cannot be
        // observed between the stores. Preserve any side effects and exceptions
        // from evaluating the first right-hand side.
        return plan;
    }
}
