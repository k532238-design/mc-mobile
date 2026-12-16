using System;

namespace MarvelChampionsPC.Mobile.Bridge
{
    /// <summary>
    /// 브릿지에서 화면(WKWebView)으로 메시지 한 건을 보내는 통로.
    ///
    /// 엔진은 자기 스레드에서 이 메서드를 부르고, iOS 쪽 구현은 메인 스레드로 넘겨
    /// <c>EvaluateJavaScript</c> 로 JS 의 <c>MC.recv(json)</c> 를 호출한다.
    /// 리눅스 검증용 하네스(tools/mobile_bridge)는 콘솔에 그대로 찍는 구현을 쓴다.
    /// </summary>
    public interface IWebPresenter
    {
        void Post(string json);
    }
}
