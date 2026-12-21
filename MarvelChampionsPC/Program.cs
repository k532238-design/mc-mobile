using System;
using System.Windows;
using System.Windows.Threading;
using MarvelChampionsPC.Engine;
using MarvelChampionsPC.Ui;

namespace MarvelChampionsPC
{
    public static class Program
    {
        [STAThread]
        public static void Main()
        {
            // 예상치 못한 오류로 창이 그냥 사라지지 않게 알려 준다.
            AppDomain.CurrentDomain.UnhandledException += (s, e) =>
            {
                var ex = e.ExceptionObject as Exception;
                MessageBox.Show("예기치 못한 오류: " + (ex != null ? ex.ToString() : "알 수 없음"), "오류");
            };

            var app = new Application
            {
                ShutdownMode = ShutdownMode.OnMainWindowClose
            };
            var window = new MainWindow();
            app.DispatcherUnhandledException += (s, e) =>
            {
                // 버려진 판의 엔진 루프를 끊는 내부 신호 — 사용자 오류가 아니므로 창 없이 삼킨다.
                // (난독화 빌드에서는 'A.k' 같은 이름만 보여 원인 파악이 안 됐다.)
                if (e.Exception is GameAbandonedException)
                {
                    e.Handled = true;
                    return;
                }
                // v3.8 — 대기 창(Pump)이 열린 채 예외가 나면 그 창의 버튼 핸들러가 실행되지 못해
                //  프레임이 영원히 남는다(게임이 멈춘 것처럼 보인다). 알리기 전에 대기를 모두 풀어 둔다.
                try { window.AbortPumps(); } catch { }
                MessageBox.Show("오류: " + e.Exception.Message + "\n\n" + e.Exception.StackTrace, "오류");
                e.Handled = true;
            };

            app.MainWindow = window;
            app.Run(window);
        }
    }
}
