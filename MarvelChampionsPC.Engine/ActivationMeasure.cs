using System.Collections.Generic;

namespace MarvelChampionsPC.Engine
{
    /// <summary>
    /// v3.15.23 — 활성화 단위 측정 스택 (과신 02031 "이 활성화로 위협/피해 3 이상 놓였으면").
    /// 전에는 활성화 전후 총량을 비교해 음모 완료로 사라진 위협, 부스트 ★·보복 같은
    /// 부수 피해와 섞였다. 이제 암약 활성화가 메인 음모에 실제로 놓은 위협과, 공격
    /// 활성화가 대상에게 실제로 입힌 피해(강인함·방지로 0이 된 피해는 "놓인 피해"가
    /// 아니므로 세지 않는다 — 원문 "damage was placed by this activation")만 프레임에
    /// 누적한다. VillainScheming/VillainAttacks가 프레임을 열고 닫으므로, 부스트 ★로
    /// 중첩 활성화가 일어나도 안쪽 프레임에만 쌓이고 바깥 프레임과 섞이지 않는다.
    /// </summary>
    public sealed class ActivationMeasureFrame
    {
        public int ThreatPlaced;
        public int DamageDealt;
    }

    public partial class Game
    {
        private readonly Stack<ActivationMeasureFrame> _activationMeasureStack =
            new Stack<ActivationMeasureFrame>();

        /// <summary>가장 최근에 끝난 활성화의 측정값 (과신 핸들러가 직후에 읽는다).</summary>
        public ActivationMeasureFrame LastActivationMeasure = new ActivationMeasureFrame();

        public void BeginActivationMeasure()
        {
            _activationMeasureStack.Push(new ActivationMeasureFrame());
        }

        public void EndActivationMeasure()
        {
            if (_activationMeasureStack.Count > 0)
                LastActivationMeasure = _activationMeasureStack.Pop();
        }

        /// <summary>암약 활성화가 메인 음모에 실제로 놓은 위협을 현재 프레임에 누적.</summary>
        public void RecordActivationThreat(int amount)
        {
            if (amount > 0 && _activationMeasureStack.Count > 0)
                _activationMeasureStack.Peek().ThreatPlaced += amount;
        }

        /// <summary>공격 활성화가 실제로 입힌 피해(압살 초과 이전분 포함)를 현재 프레임에 누적.</summary>
        public void RecordActivationDamage(int amount)
        {
            if (amount > 0 && _activationMeasureStack.Count > 0)
                _activationMeasureStack.Peek().DamageDealt += amount;
        }
    }
}
