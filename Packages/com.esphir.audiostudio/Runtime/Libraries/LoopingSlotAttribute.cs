// Marks a library slot whose sound must loop so the validator can flag one that does not
using System;

namespace AudioStudio
{
    [AttributeUsage(AttributeTargets.Field)]
    public class LoopingSlotAttribute : Attribute
    {
    }
}
