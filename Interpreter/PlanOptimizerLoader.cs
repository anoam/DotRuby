using System.Reflection;
using System.Runtime.Loader;

namespace DotRuby.Interpreter;

internal static class PlanOptimizerLoader
{
    public static IPlanOptimizer Load()
    {
        var configuredPath = Environment.GetEnvironmentVariable("DOTRUBY_OPTIMIZER_PATH");
        var path = string.IsNullOrWhiteSpace(configuredPath)
            ? Path.Combine(AppContext.BaseDirectory, "DotRuby.Optimizer.dll")
            : Path.GetFullPath(configuredPath);

        if (!File.Exists(path))
            throw new FileNotFoundException($"Plan optimizer not found at '{path}'. Build Optimizer or set DOTRUBY_OPTIMIZER_PATH.");

        try
        {
            var assembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(path);
            var type = assembly.GetType("DotRuby.Optimizer.PlanOptimizer", throwOnError: true)!;
            if (!typeof(IPlanOptimizer).IsAssignableFrom(type) || type.IsAbstract)
                throw new InvalidDataException($"Plan optimizer '{path}' does not implement IPlanOptimizer.");

            return (IPlanOptimizer)Activator.CreateInstance(type)!;
        }
        catch (Exception error) when (error is BadImageFormatException or FileLoadException or
            TypeLoadException or MissingMethodException or TargetInvocationException)
        {
            throw new InvalidDataException($"Could not load plan optimizer '{path}': {error.Message}", error);
        }
    }
}
