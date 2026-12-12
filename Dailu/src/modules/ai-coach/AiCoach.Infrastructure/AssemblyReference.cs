using System.Reflection;
using AiCoach.Infrastructure.Database;

namespace AiCoach.Infrastructure;

public static class AssemblyReference
{
    public static Assembly Assembly => typeof(AiCoachDbContext).Assembly;
}
