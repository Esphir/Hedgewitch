// Marks a library slot that may stay empty so the validator does not list it as missing
using System;

namespace AudioStudio
{
    [AttributeUsage(AttributeTargets.Field)]
    public class OptionalSlotAttribute : Attribute
    {
    }
}
