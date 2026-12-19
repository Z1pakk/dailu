using System.Reflection;

namespace HabitEntry.DataTransfer;

public static class AssemblyReference
{
    public static Assembly Assembly => typeof(AssemblyReference).Assembly;
}
