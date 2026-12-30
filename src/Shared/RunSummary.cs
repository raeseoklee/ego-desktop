#nullable enable
using System;
using System.IO;
using System.Linq;

sealed record RunSummary(string format,string outcome,int failedStep,string[] operations,long durationMs,int frames,string backend="Child",string? machine=null)
{
    public void Validate()
    {
        if(format!="ego-desktop/1" || outcome is not ("PASS" or "STOP") ||
            operations==null || operations.Length>64 || operations.Any(x=>string.IsNullOrEmpty(x) || x.Length>32) ||
            failedStep<0 || failedStep>operations.Length || durationMs<0 || frames<0)
            throw new InvalidDataException("Invalid run summary");
    }
    public static object Compare(RunSummary baseline,RunSummary current)
    {
        baseline.Validate();
        current.Validate();
        int common=0;
        while(common<Math.Min(baseline.operations.Length,current.operations.Length)
            && baseline.operations[common]==current.operations[common])common++;
        return new {
            baseline,current,
            outcomeChanged=baseline.outcome!=current.outcome,
            firstOperationDifference=common==Math.Max(baseline.operations.Length,current.operations.Length)?(int?)null:common+1,
            durationDeltaMs=current.durationMs-baseline.durationMs,
            frameDelta=current.frames-baseline.frames
        };
    }
}
