#nullable enable
using System.Threading.Tasks;

namespace MarvelChampionsPC.Relay.Tests
{
    public static class Program
    {
        public static async Task<int> Main(string[] args)
        {
            RelayServerTests.Register();
            return await TestRunner.RunAllAsync();
        }
    }
}
