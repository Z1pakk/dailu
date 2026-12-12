using System.Reflection;

namespace AiCoach.Integrations;

public static class AssemblyReference
{
    public static Assembly Assembly => typeof(AssemblyReference).Assembly;
}
