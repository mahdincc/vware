using System;
using System.Threading.Tasks;

namespace VWare.Dashboard.Services
{
    public interface ICalculatorRunner
    {
        Task RunCalculatorAsync();
        bool IsRunning { get; }
        DateTime? LastRun { get; }
    }
}