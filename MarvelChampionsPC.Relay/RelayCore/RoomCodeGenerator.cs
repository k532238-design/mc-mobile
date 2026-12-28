#nullable enable
using System.Security.Cryptography;

namespace MarvelChampionsPC.Relay
{
    /// <summary>난수 원천(테스트에서 스크립트로 대체 가능).</summary>
    public interface IRelayRandom
    {
        /// <summary>0 이상 exclusiveUpperBound 미만의 정수.</summary>
        int NextInt(int exclusiveUpperBound);
    }

    public sealed class CryptoRelayRandom : IRelayRandom
    {
        public static readonly CryptoRelayRandom Instance = new();
        public int NextInt(int exclusiveUpperBound) => RandomNumberGenerator.GetInt32(exclusiveUpperBound);
    }

    /// <summary>
    /// 방 코드 생성기. 길이·문자 집합은 RelayConfig 상수다.
    /// 혼동 문자(I·L·O·0·1)를 뺀 대문자/숫자 알파벳(31자)으로 만든다.
    /// 충돌 재시도·6자리 확장 정책은 RelayServer.AllocateRoomCodeLocked가 가진다.
    /// </summary>
    public sealed class RoomCodeGenerator
    {
        private readonly RelayConfig _config;
        private readonly IRelayRandom _random;

        public RoomCodeGenerator(RelayConfig config, IRelayRandom random)
        {
            _config = config;
            _random = random;
        }

        public string Generate(int length)
        {
            var alphabet = _config.RoomCodeAlphabet;
            var chars = new char[length];
            for (int i = 0; i < length; i++)
                chars[i] = alphabet[_random.NextInt(alphabet.Length)];
            return new string(chars);
        }
    }
}
