using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PluginFXTFGX
{
    /// <summary>
    /// 別スレッドで独立して動作するユーザーインターフェイスウインドウ（フォーム）を提供する。
    /// </summary>
    /// <para>ver1.0</para>
    public class IndependentForm : Form
    {
        #region フィールド

        /// <summary>
        /// フォームのメッセージループを実行するスレッド
        /// </summary>
        private System.Threading.Thread uiThread;

        /// <summary>
        /// uiThreadでCloseメソッドを実行させるためのデリゲート
        /// </summary>
        private delegate void closeDelegate();
        #endregion

        #region コンストラクタ
        /// <summary>
        /// コンストラクタ
        /// </summary>
        /// <para>ビューデザイナーでこの引数のないコンストラクタが必要</para>
        /// <para>実質はpublic IndependentForm(ThreadPriority priority)で初期化を行う</para>
        public IndependentForm() : this(ThreadPriority.Normal)
        {
        }

        /// <summary>
        /// コンストラクタ
        /// </summary>
        /// <param name="priority">スレッドの優先度</param>
        public IndependentForm(ThreadPriority priority)
        {
            uiThread = new Thread(new ThreadStart(MainThread));
            uiThread.Priority = priority;
            uiThread.SetApartmentState(ApartmentState.STA);
        }
        #endregion

        #region メソッド
        /// <summary>
        /// フォームのコントロールを初期化するInitializeComponentメソッドの仮想メソッド
        /// </summary>
        /// <para>抽象メソッドにするべきだが、仮想メソッドとしなければビューデザイナーが動作しない</para>
        protected virtual void InitializeComponent() { }

        /// <summary>
        /// uiThreadで実行されるメソッド。
        /// フォームのコントロールを初期化し、フォーム（メッセージループ）を実行する。
        [STAThread]
        private void MainThread()
        {
            //InitializeComponent();
            Application.Run(this);
        }

        /// <summary>
        /// 別スレッドでフォームを実行する。
        /// </summary>
        public void Run()
        {
            uiThread.Start();
        }

        /// <summary>
        /// 別スレッドで独立して実行しているフォームを終了する
        /// </summary>
        public void Exit()
        {
            if (this.InvokeRequired)
            {
                //フォームが別スレッドでInvokeが必要な場合
                this.BeginInvoke(new closeDelegate(this.Close));
                uiThread.Join();
            }
            else
            {
                //すでにフォームが閉じられている、
                //あるいは、ミスで同一スレッドでExitメソッドを呼び出してしまっており、
                //Invokeが不必要な場合。
                this.Close();

                //すでにフォームが閉じられている場合念のためuiThreadの終了を待つ。
                //同一スレッドの場合は待たない。
                if (Thread.CurrentThread.ManagedThreadId != uiThread.ManagedThreadId)
                {
                    uiThread.Join();
                }
            }
        }
        #endregion
    }
}
