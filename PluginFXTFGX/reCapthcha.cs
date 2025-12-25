using Microsoft.Web.WebView2.Core;
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PluginFXTFGX
{

    public partial class reCapthcha : IndependentForm
    {
        public string token;
        static void WaitTask(Task task)
        {
            while (!task.IsCompleted)
            {
                Application.DoEvents();
            }
            if (task.Exception != null)
            {
                throw task.Exception;
            }
        }
        public reCapthcha(ThreadPriority priority):base(priority)
        {
            InitializeComponent();
        }

        private void reCapthcha_Load(object sender, EventArgs e)
        {
            InitializeAsync();
            this.Width = 0;
            this.Height = 0;
            this.Top = -30000;
            this.Left = -30000;

        }
        /*protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
        } */
        private void reCapthcha_Shown(object sender, EventArgs e)
        {
            Task.Run(() =>
            {
                Thread.Sleep(2000);
                if (this.InvokeRequired)
                {
                    this.Invoke((MethodInvoker)(() => {
                        doreCaptcha();
                        }));
                }
                else
                {
                    doreCaptcha();
                }
            });

        }
        private  void InitializeAsync()
        {
            WaitTask(webView.EnsureCoreWebView2Async());

            webView.CoreWebView2.WebMessageReceived += MessageReceived;
            webView.Source = new Uri("https://gx-live.fxtrade.co.jp/");
        }
        private void MessageReceived(object sender, CoreWebView2WebMessageReceivedEventArgs args)
        {
            string text = args.TryGetWebMessageAsString();
            token = text;
            //MessageBox.Show(text);
        }
        private async void doreCaptcha()
        {
            string script = "var form = document.createElement('form');" +
                            "var button = document.createElement('button');" +
                            //"form.id = 'recaptcha';" +
                            //"form.class='g-recaptcha-response';" +
                            "form.appendChild(button);" +
                            "document.body.appendChild(form);" +
                            "button.onclick = onClick();" +
                            "function onClick() {" +
                            //"    var action_name = 'login';" +
                            "    grecaptcha.execute('6LfWJvgaAAAAAJ0b0q_OKcydTALjxcb2uZaNELAC', { action:'login' }).then(function(token) {" +
                            "　　　　window.chrome.webview.postMessage(token);" +
                            "　　});;" +
                            "}";
            //File.ReadAllText(@"C:\Develop\recaptcha.html");
            await webView.ExecuteScriptAsync(script);
        }

        private void reCapthcha_FormClosed(object sender, FormClosedEventArgs e)
        {

        }
        public void doClose()
        {
            if (this.InvokeRequired)
            {
                this.Invoke((MethodInvoker)(() => {
                    this.Close();
                }));
            }
            else
            {
                this.Close();
            }
        }

    }
}
