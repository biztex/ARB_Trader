using PluginBase;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Cache;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using HtmlAgilityPack;
using Newtonsoft.Json;
using WebSocket4Net;

namespace PluginMONEX
{
    public class Main : PluginBase.CBase, PluginBase.IClient

    {
        log4net.ILog log = log4net.LogManager.GetLogger(System.Reflection.MethodBase.GetCurrentMethod().DeclaringType);

        public static Dictionary<int, string> _idToSymbol = new Dictionary<int, string>();
        public static Dictionary<string, int> _symbolToId = new Dictionary<string, int>();
        private bool demo = true;
        private Quote quote = null;
        public Dictionary<int, int> _lots = new Dictionary<int, int>();
        public Dictionary<int, int> _sides = new Dictionary<int, int>();
        private System.Threading.Timer heartbeatTimer;
        private string jsessionid = null;
        private string secureKey = null;
        public WebSocket4Net.WebSocket socket;

        public Dictionary<string, int> _errorToCode = new Dictionary<string, int>()
        {
            {"FXTH0003",  OrderResult.ERROR_SLIPPED},
            {"1222",  OrderResult.ERROR_SHORTAGE},
            {"1227",  OrderResult.ERROR_CONCURRENT},
            {"1217",  OrderResult.ERROR_REJECTED}
        };
        public Main()
        {

            if (_idToSymbol.Count == 0)
            {
                _idToSymbol.Add(1, "USDJPY");
                _idToSymbol.Add(2, "EURJPY");
                _idToSymbol.Add(3, "GBPJPY");
                _idToSymbol.Add(4, "AUDJPY");
                _idToSymbol.Add(5, "NZDJPY");
                _idToSymbol.Add(6, "ZARJPY");
                _idToSymbol.Add(7, "CADJPY");
                _idToSymbol.Add(8, "CHFJPY");
                _idToSymbol.Add(9, "HKDJPY");
                _idToSymbol.Add(10, "SGDJPY");
                _idToSymbol.Add(11, "EURUSD");
                _idToSymbol.Add(12, "GBPUSD");
                _idToSymbol.Add(13, "AUDUSD");
                _idToSymbol.Add(14, "NZDUSD");
                _idToSymbol.Add(15, "USDCHF");
                _idToSymbol.Add(16, "GBPCHF");
                _idToSymbol.Add(17, "EURGBP");
                _idToSymbol.Add(18, "EURCHF");
                _idToSymbol.Add(19, "AUDCHF");
                _idToSymbol.Add(20, "NZDCHF");
                _idToSymbol.Add(21, "AUDNZD");
                _idToSymbol.Add(22, "NOKJPY");
                _idToSymbol.Add(23, "TRYJPY");
            }
            if (_symbolToId.Count == 0)
            {
                foreach (KeyValuePair<int, string> kv in _idToSymbol)
                {
                    _symbolToId.Add(kv.Value, kv.Key);
                }
            }
            /*Process p = null;
            try
            {
                string apppath = HttpContext.Current.Server.MapPath(".");
                ProcessStartInfo info = new ProcessStartInfo();
                info.FileName = Path.Combine(apppath, apppath, @"YJFX MT4 Chart\terminal.exe");
                info.WorkingDirectory = Path.Combine(apppath, apppath, @"YJFX MT4 Chart\");
                p= Process.Start(info); 
            }catch(Exception e)
            {
                log.Error("MT4 run:" + e.Message);
            } */

        }
        public string Name
        {
            get
            {
                return "MonexFX";
            }
        }

        public string Prefix
        {
            get
            {
                return "MONEX";
            }
        }

        public bool Tradable { get { return false; } }

        public bool Start(List<string> symbols, string id, string password, bool dm)
        {
            log.Info("Start");
            _lots.Clear();
            _sides.Clear();
            demo = dm;
            //quote = new Quote(Host, jsessionid, ID);
            /*if (!quote.Start(symbols))
            {
                Host.SetError(Name + "のMT4に接続できませんでした。");
                log.Error("MT4 Connect Failed");
                //logoff();
                return false;
            } */
            string res = login(id, password);
            if (res != null)
            {
                Host.SetError(Name + "のログインに失敗しました。" + " - " + res);
                log.Error("Login Failed:" + id + "-" + password);
                return false;
            }
            Host.AddInfoHistory(Name + "にログインしました。");

            List<KeyValuePair<string, string>> ck = new List<KeyValuePair<string, string>>();
            string url = (demo) ? "https://live-mfx.monex.co.jp/fxcrichpresen-otc/" : "https://live-mfx.monex.co.jp/fxcrichpresen-otc/";
            CookieCollection cc = cookies.GetCookies(new Uri(url));
            foreach (System.Net.Cookie cookie in cc)
            {
                KeyValuePair<string, string> kp = new KeyValuePair<string, string>(cookie.Name, cookie.Value);

                ck.Add(kp);
            }
            url = (demo) ? "https://live-mfx.monex.co.jp": "https://live-mfx.monex.co.jp";
            CookieCollection cc2 = cookies.GetCookies(new Uri(url));
            foreach (System.Net.Cookie cookie in cc2)
            {
                KeyValuePair<string, string> kp = new KeyValuePair<string, string>(cookie.Name, cookie.Value);

                ck.Add(kp);
            }
            /* List<KeyValuePair<string, string>> uk = new List<KeyValuePair<string, string>>();
            uk.Add(new KeyValuePair<string, string>("resource", "fxcrichpresen-otc/socket.io"));
            uk.Add(new KeyValuePair<string, string>("query", "clientType=pc"));
            uk.Add(new KeyValuePair<string, string>("max reconnection attempts", "6"));
            */

            socket = new WebSocket("wss://live-mfx.monex.co.jp/fxcrichpresen-otc/socket.io/1/?clientType=pc&t=" +GetCurrentMilli(), "", ck);
            socket.Open();
            socket.Opened += new EventHandler(websocket_Opened);
            socket.Error += new EventHandler<SuperSocket.ClientEngine.ErrorEventArgs>(websocket_Error);
            socket.Closed += new EventHandler(websocket_Closed);
            socket.MessageReceived += new EventHandler<MessageReceivedEventArgs>(websocket_MessageReceived);
            socket.DataReceived += new EventHandler<WebSocket4Net.DataReceivedEventArgs>(websocket_DataReceived);
            //socket.AllowUnstrustedCertificate = true;

            log.Debug("End");
            return true;
        }
        public void Stop()
        {
            log.Info("Start");
            if (heartbeatTimer != null)
            {
                heartbeatTimer.Dispose();
            }
            if (quote != null)
            {
                quote.Stop();
            }
            quote = null;
            logoff();
            Debug.WriteLine("Stoped");
        }

        private void websocket_Opened(object sender, EventArgs e)
        {
            log.Debug("Start");
            sendSubscribeSignal();
            sendSubscribePrice();
            log.Debug("End");
        }
        private void sendSubscribePrice()
        {
            //byte[] buf = new byte[100];

        }
        private void sendSubscribeSignal()
        {
            if (jsessionid != null)
            {
            }
        }

        private void websocket_Error(object sender, SuperSocket.ClientEngine.ErrorEventArgs e)
        {
        }
        private void websocket_Closed(object sender, EventArgs e)
        {
        }
        private void websocket_MessageReceived(object sender, MessageReceivedEventArgs e)
        {
        }

        private void websocket_DataReceived(object sender, WebSocket4Net.DataReceivedEventArgs e)
        {


        }
        [MethodImpl(MethodImplOptions.Synchronized)]
        public OrderResult QueryNewOrder(string symbol, int lots, int side, int type, int cross, decimal rate, decimal slip, string extra)
        {
            DateTime intime = DateTime.Now;
            log.Debug("Start");
            int sid = _symbolToId[symbol];
            string param = "";
            string url;
            if (type == MARKET)
            {
                param += "tkt=" + sid.ToString() + "&";
                param += "thn=" + (lots * 10000).ToString() + "&";
                param += "bbt=" + (side + 1).ToString() + "&";
                param += "gnp=" + rate.ToString() + "&";
                param += "slp=" + slip.ToString() + "&";
                param += "cnld=0&";
                param += "cnl=1&";
                url = (demo) ? "https://fx.rakuten-sec.co.jp/api/APIASStreamingOrder" : "https://fx.rakuten-sec.co.jp/api/APIASStreamingOrder";
            }
            else
            {
                param += "selectCurrency=" + _symbolToId[symbol].ToString() + "&";
                param += "selectExecCond=1&";
                param += "selectValidity=9&";
                param += "selectBuySell=" + (side + 1).ToString() + "&";
                param += "amount2=" + lots.ToString() + "&";
                param += "amount1=0&";
                param += "rate=" + rate.ToString() + "&";
                param += "slippage=" + slip.ToString() + "&";
                //param += "token=" + pageHash + "&";
                param += "status=COMPLETE&";
               /// param += "pageHash=" + pageHash + " & ";
                url = (demo) ? "https://fx.rakuten-sec.co.jp/web/order/open/leave.action" : "https://fx.rakuten-sec.co.jp/web/order/open/leave.action";
            }
            List<string> result = new List<string>();

            using (HttpWebResponse res = Order2(url, param, symbol))
            {

                try
                {
                    using (Stream resStream = res.GetResponseStream())
                    using (StreamReader reader = new StreamReader(resStream, Encoding.GetEncoding("UTF-8")))
                    {
                        while (!reader.EndOfStream)
                        {
                            result.Add(reader.ReadLine());
                        }
                    }
                }
                catch (Exception e)
                {
                    log.Error("Result Error:" + e.Message);
                    Debug.WriteLine("Result Error:" + e.Message);
                }
            }
            OrderResult or = new OrderResult();

            try
            {
                if (result.Count > 0)
                {
                    string line = result[0];
                    string[] items = line.Split('\t');
                    or = new OrderResult();
                    or.Status = int.Parse(items[0]);
                    if (or.Status == OrderResult.STAUS_OK)
                    {
                        or.Date = DateTime.ParseExact(items[2],
                                           "yyyyMMddHHmmssfff", CultureInfo.InvariantCulture);

                        if (result.Count > 1)
                        {
                            line = result[1];
                            string[] items2 = line.Split('\t');
                            if (int.Parse(items2[0]) == 1)
                            {


                                or.Contracts = new List<ContractInfo>();
                                ContractInfo con = new ContractInfo();
                                con.Lots = lots;
                                _lots.Add(sid, con.Lots);
                                _sides.Add(sid, side);
                                //MatchCollection r = Regex.Matches(items2[1], @".*レート：([0-9\.]*)");
                                try
                                {
                                    //Match m = r[1];
                                    //con.Rate = decimal.Parse(m.Value);// decimal.Parse(items2[1].Substring(items2[1].IndexOf(":")+1));
                                    string rt = items2[1].Substring(items2[1].IndexOf("レート：") + 4);
                                    rt = rt.Substring(0, rt.IndexOf("で"));
                                    con.Rate = decimal.Parse(rt);
                                }
                                catch (Exception e)
                                {
                                    con.Rate = rate;
                                    log.Error("Result rate Error:" + e.Message);
                                    Debug.WriteLine("Result rate Error:" + e.Message);
                                }
                                or.Contracts.Add(con);
                            }
                            else
                            {
                                or.Status = OrderResult.STAUS_ERROR;
                                or.Error = new List<ErrorInfo>();
                                or.Error.Add(ConvertToErrorInfo("2 " + items2[1]));

                            }

                        }
                        else
                        {
                            log.Error("Contract info None");
                            Debug.WriteLine("Contract info None");
                            or.Error = new List<ErrorInfo>();
                            or.Error.Add(ConvertToErrorInfo("998 約定レートを取得できませんでした。"));
                            or.Contracts = new List<ContractInfo>();
                            ContractInfo con = new ContractInfo();
                            con.Lots = lots;
                            con.Rate = rate;
                            or.Contracts.Add(con);
                            _lots.Add(sid, con.Lots);
                            _sides.Add(sid, side);
                        }
                    }
                    else
                    {
                        or.Status = OrderResult.STAUS_ERROR;
                        or.Error = new List<ErrorInfo>();
                        or.Error.Add(ConvertToErrorInfo(items[1]));
                    }
                }
                else
                {
                    log.Error("Result None");
                    Debug.WriteLine("Result None");
                    or.Error = new List<ErrorInfo>();
                    or.Error.Add(ConvertToErrorInfo("999 結果を取得できませんでした。"));

                }
            }
            catch (Exception e)
            {
                log.Error("Result Serialize Error:" + e.Message);
                Debug.WriteLine("Result Serialize Error:" + e.Message);
                if (or.Contracts != null)
                {
                    if (or.Contracts.Count == 0)
                    {
                        ContractInfo con = new ContractInfo();
                        con.Lots = lots;
                        con.Rate = rate;
                        or.Contracts.Add(con);
                        int x;
                        if (_lots.TryGetValue(sid, out x))
                        {
                            _lots.Remove(sid);
                        }
                        _lots.Add(sid, con.Lots);
                        if (_sides.TryGetValue(sid, out x))
                        {
                            _sides.Remove(sid);
                        }
                        _sides.Add(sid, side);
                    }

                }
            }
            return or;
        }
        [MethodImpl(MethodImplOptions.Synchronized)]
        public OrderResult QueryCancelLimitOrder(string ordernum)
        {
            return null;
        }

        [MethodImpl(MethodImplOptions.Synchronized)]
        public OrderResult QueryAllCloseOrder(string symbol, decimal bidrate, decimal askrate, decimal slip, string extra)
        {
            DateTime intime = DateTime.Now;
            log.Debug("Start");
            int id = _symbolToId[symbol];
            int lot = 0;
            _lots.TryGetValue(id, out lot);
            int side = 0;
            _sides.TryGetValue(id, out side);
            string url = "";
            string param = "";
            if (lot == 0)
            {
                param += "tka.tkt=" + _symbolToId[symbol].ToString() + "&";
                param += "cnld=0&";
                param += "cnl=1&";

                url = (demo) ? "https://fx.rakuten-sec.co.jp/api/APIAllSettleOrder" : "https://fx.rakuten-sec.co.jp/api/APIAllSettleOrder";
            }
            else
            {
                //_lots.Remove(id);
                param += "tkt=" + _symbolToId[symbol].ToString() + "&";
                param += "thn=" + (lot * 10000).ToString() + "&";
                if (side == 1)//if open=SELL
                {
                    param += "bbt=1&"; //BUY
                    param += "gnp=" + askrate.ToString() + "&";
                }
                else
                {
                    param += "bbt=2&"; //SELL
                    param += "gnp=" + bidrate.ToString() + "&";
                }
                param += "slp=" + slip.ToString() + "&";
                param += "cnld=0&";
                param += "cnl=1&";
                url = (demo) ? "https://fx.rakuten-sec.co.jp/api/APIASStreamingOrder" : "https://fx.rakuten-sec.co.jp/api/APIASStreamingOrder";

            }
            List<string> result = new List<string>();

            using (HttpWebResponse res = Order2(url, param, symbol))
            {

                try
                {
                    using (Stream resStream = res.GetResponseStream())
                    using (var reader = new StreamReader(resStream, Encoding.GetEncoding("UTF-8")))
                    {
                        while (!reader.EndOfStream)
                        {
                            result.Add(reader.ReadLine());
                        }
                    }
                }
                catch (Exception e)
                {
                    log.Error("Result Error:" + e.Message);
                    Debug.WriteLine("Result Error:" + e.Message);
                }
            }
            OrderResult or = new OrderResult();
            try
            {
                if (result.Count > 0)
                {
                    string line = result[0];
                    string[] items = line.Split('\t');
                    or = new OrderResult();
                    or.Status = int.Parse(items[0]);
                    if (or.Status == OrderResult.STAUS_OK)
                    {
                        or.Date = DateTime.ParseExact(items[2],
                                           "yyyyMMddHHmmssfff", CultureInfo.InvariantCulture);
                        _lots.Remove(id);
                        _sides.Remove(id);

                        if (result.Count > 1)
                        {
                            line = result[1];
                            string[] items2 = line.Split('\t');
                            if (int.Parse(items2[0]) == 1)
                            {


                                or.Contracts = new List<ContractInfo>();
                                ContractInfo con = new ContractInfo();
                                con.Lots = lot;

                                //MatchCollection r = Regex.Matches(items2[1], @".*レート：([0-9\.]*)");
                                try
                                {
                                    //Match m = r[1];
                                    //con.Rate = decimal.Parse(m.Value);// decimal.Parse(items2[1].Substring(items2[1].IndexOf(":")+1));
                                    string rt = items2[1].Substring(items2[1].IndexOf("レート：") + 4);
                                    rt = rt.Substring(0, rt.IndexOf("で"));
                                    con.Rate = decimal.Parse(rt);
                                }
                                catch (Exception e)
                                {
                                    con.Rate = (askrate != 0) ? askrate : bidrate;
                                    log.Error("Result rate Error:" + e.Message);
                                    Debug.WriteLine("Result rate Error:" + e.Message);
                                }
                                or.Contracts.Add(con);
                            }
                            else
                            {
                                or.Status = OrderResult.STAUS_ERROR;
                                or.Error = new List<ErrorInfo>();
                                or.Error.Add(ConvertToErrorInfo("2 " + items2[1]));

                            }
                            /*line = result[1];
                            string[] items2 = line.Split('\t');
                            or.Contracts = new List<ContractInfo>();
                            ContractInfo con = new ContractInfo();
                            con.Lots = lot;
                            MatchCollection r = Regex.Matches(items2[1], @".*：([0-9\.]*)");
                            try
                            {
                                Match m = r[1];
                                con.Rate = decimal.Parse(m.Value);// decimal.Parse(items2[1].Substring(items2[1].IndexOf(":")+1));
                            }
                            catch (Exception e)
                            {
                                con.Rate = (askrate != 0) ? askrate : bidrate;
                                log.Error("Result rate Error:" + e.Message);
                                Debug.WriteLine("Result rate Error:" + e.Message);
                            }
                            or.Contracts.Add(con);*/

                        }
                        else
                        {
                            or.Contracts = new List<ContractInfo>();
                            ContractInfo con = new ContractInfo();
                            con.Lots = lot;
                            con.Rate = (askrate != 0) ? askrate : bidrate;
                            or.Contracts.Add(con);

                        }
                    }
                    else
                    {
                        or.Status = OrderResult.STAUS_ERROR;
                        or.Error = new List<ErrorInfo>();
                        or.Error.Add(ConvertToErrorInfo(items[1]));
                    }
                }
                else
                {
                    _lots.Remove(id);
                    log.Error("Result None");
                    Debug.WriteLine("Result None");
                    or.Error = new List<ErrorInfo>();
                    or.Error.Add(ConvertToErrorInfo("999 結果を取得できませんでした。"));

                }
            }
            catch (Exception e)
            {
                _lots.Remove(id);
                log.Error("Result Serialize Error:" + e.Message);
                Debug.WriteLine("Result Serialize Error:" + e.Message);
            }
            return or;
        }

        public HttpWebResponse Order2(string url, string dic, string symbol)
        {
            log.Debug("Start");

            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "POST";

            string param = dic;

            byte[] data = Encoding.ASCII.GetBytes(param);

            req.ContentType = "application/x-www-form-urlencoded; charset=UTF-8";
            req.Accept = "text/plain, */*; q=0.01";

            WebHeaderCollection col = req.Headers;
            col.Add("Accept-Encoding", "gzip, deflate, br");
            col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
            col.Add("Pragma", "no-cache");
            col.Add("X-Requested-With", "XMLHttpRequest");
            col.Add("Origin", (demo) ? "https://fx.rakuten-sec.co.jp" : "https://fx.rakuten-sec.co.jp");

            req.CachePolicy = new HttpRequestCachePolicy(HttpRequestCacheLevel.NoCacheNoStore);
            req.KeepAlive = true;
            req.Host = (demo) ? "fx.rakuten-sec.co.jp" : "fx.rakuten-sec.co.jp";
            req.Referer = (demo) ? "https://fx.rakuten-sec.co.jp/web/PIATT/RunSpeed0.html?1.2" : "https://fx.rakuten-sec.co.jp/web/PIATT/RunSpeed0.html?1.2";
            req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";

            req.CookieContainer = cookies;
            req.CookieContainer.Add(new Uri("https://fx.rakuten-sec.co.jp/"), new System.Net.Cookie("SPEED_HEARTBEAT0", GetCurrentMilli().ToString()));
            req.ContentLength = data.Length;


            using (Stream reqStream = req.GetRequestStream())
            {
                reqStream.Write(data, 0, data.Length);
            }
            HttpWebResponse res = (HttpWebResponse)req.GetResponse();
            return res;
        }

        // 信頼できないSSL証明書を「問題なし」にするメソッド
        private bool OnRemoteCertificateValidationCallback(
          Object sender,
          X509Certificate certificate,
          X509Chain chain,
          SslPolicyErrors sslPolicyErrors)
        {
            return true;  // 「SSL証明書の使用は問題なし」と示す
        }

        private string login(string id, string pass)
        {
            log.Debug("Start");
            if (cookies != null)
            {
                logoff();
            }
            cookies = new CookieContainer();
            bool logined = false;

            try
            {
                 //login 
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create((demo) ? "https://live-mfx.monex.co.jp/fxcwebpresen-otc/Login.do" : "https://live-mfx.monex.co.jp/fxcwebpresen-otc/Login.do");
                req.Method = "POST";

                string param = "";
                var dic = new Dictionary<string, string>();
                dic["loginId"] = id;
                dic["password"] = pass;
                dic["actionMethod"] = "doLogin";

                foreach (string key in dic.Keys)
                    param += String.Format("{0}={1}&", key, dic[key]);

                byte[] data = Encoding.ASCII.GetBytes(param);


                req.ContentType = "application/x-www-form-urlencoded";
                req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                req.KeepAlive = true;
                WebHeaderCollection col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                col.Add("Upgrade-Insecure-Requests", "1");
                req.Host = (demo) ? "live-mfx.monex.co.jp" : "live-mfx.monex.co.jp";
                req.Referer = (demo) ? "http://www.monexfx.co.jp/logins/" : "http://www.monexfx.co.jp/logins/";
                req.CookieContainer = cookies;
                req.ContentLength = data.Length;

                using (Stream reqStream = req.GetRequestStream())
                    reqStream.Write(data, 0, data.Length);
                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                {
                  log.Debug("res:" + res.StatusDescription);
                }


                //richpresen.do
                string k1 = "";
                string k2 = "";
                string refurl = "";
                req = (HttpWebRequest)WebRequest.Create((demo) ? "https://live-mfx.monex.co.jp/fxcwebpresen-otc/richpresen.do" : "https://live-mfx.monex.co.jp/fxcwebpresen-otc/richpresen.do");
                req.Method = "GET";
                req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                //req.AllowAutoRedirect = false;
                req.KeepAlive = true;
                col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, sdch, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                col.Add("Upgrade-Insecure-Requests", "1");
                req.Host = (demo) ? "live-mfx.monex.co.jp" : "live-mfx.monex.co.jp";
                req.Referer = (demo) ? "https://live-mfx.monex.co.jp/fxcwebpresen-otc/Frameset.do" : "https://live-mfx.monex.co.jp/fxcwebpresen-otc/Frameset.do";
                req.CookieContainer = cookies;
                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                {
                    refurl = res.ResponseUri.ToString();
                    IReadOnlyDictionary<string, string> ps = ParseQueryString(res.ResponseUri);
                    ps.TryGetValue("k1", out k1);
                    ps.TryGetValue("k2", out k2);
                    log.Debug("res:" + res.StatusDescription);
                }

                //ssoLogin
                req = (HttpWebRequest)WebRequest.Create((demo) ? "https://live-mfx.monex.co.jp/fxcrichpresen-otc/app/ssoLogin" : "https://live-mfx.monex.co.jp/fxcrichpresen-otc/app/ssoLogin");
                req.Method = "POST";

                param = "";
                dic = new Dictionary<string, string>();
                dic["loginId"] = id;
                dic["k1"] = k1;
                dic["k2"] = k2;

                foreach (string key in dic.Keys)
                    param += String.Format("{0}={1}&", key, dic[key]);

                data = Encoding.ASCII.GetBytes(param);


                req.ContentType = "application/x-www-form-urlencoded";
                req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                req.KeepAlive = true;
                col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                col.Add("Upgrade-Insecure-Requests", "1");
                col.Add("Origin", "https://live-mfx.monex.co.jp");
                req.Host = (demo) ? "live-mfx.monex.co.jp" : "live-mfx.monex.co.jp";
                req.Referer = refurl;
                req.CookieContainer = cookies;
                req.ContentLength = data.Length;

                using (Stream reqStream = req.GetRequestStream())
                    reqStream.Write(data, 0, data.Length);

                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                {
                    log.Debug("res:" + res.StatusDescription);
                }

                req = (HttpWebRequest)WebRequest.Create((demo) ? "https://live-mfx.monex.co.jp/fxcrichpresen-otc/app/home" : "https://live-mfx.monex.co.jp/fxcrichpresen-otc/app/home");
                req.Method = "GET";
                req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                req.KeepAlive = true;
                col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, sdch, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                col.Add("Upgrade-Insecure-Requests", "1");
                req.Host = (demo) ? "live-mfx.monex.co.jp" : "live-mfx.monex.co.jp";
                req.Referer = (demo) ? "https://live-mfx.monex.co.jp/fxcrichpresen-otc/app/ssoLogin" : "https://live-mfx.monex.co.jp/fxcrichpresen-otc/app/ssoLogin";
                req.CookieContainer = cookies;
                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                {

                    string url = (demo) ? "https://live-mfx.monex.co.jp/fxcrichpresen-otc/" : "https://live-mfx.monex.co.jp/fxcrichpresen-otc/";
                    CookieCollection cc = cookies.GetCookies(new Uri(url));
                    foreach (System.Net.Cookie cookie in cc)
                    {
                        string cn = (demo) ? "JSESSIONID" : "JSESSIONID";
                        if (cookie.Name == cn)
                        {
                            logined = true;
                            jsessionid = cookie.Value;
                            log.Debug("Found JSESSIONID:" + cookie.Value);

                            break;
                        }
                    }
                    log.Debug("res:" + res.StatusDescription);
                    Dictionary<string, string> appinfo =null;
                    using (Stream sr = res.GetResponseStream())
                    {
                        HtmlAgilityPack.HtmlDocument doc = new HtmlAgilityPack.HtmlDocument();
                        doc.Load(sr);

                        foreach (HtmlNode node in doc.DocumentNode.Descendants().Where(n => n.Name == "script"))
                        {
                            if (node.InnerText.IndexOf("window.raise.appInfo") >= 0)
                            {
                                string api = node.InnerText.Substring(node.InnerText.IndexOf("window.raise.appInfo"));
                                api = api.Substring(api.IndexOf("secureKey"));
                                api = api.Substring(api.IndexOf(':'));
                                api = api.Substring(api.IndexOf('"') + 1);
                                secureKey = api.Substring(0, api.IndexOf('"'));
                                

                            }
                        }
                    }
                    if(appinfo != null)
                    {
                        appinfo.TryGetValue("secureKey", out secureKey);
                    }

                }


            }
            catch (Exception e)
            {
                log.Error("LOg off error:" + e.Message);

            }
            log.Debug("End");
             return (logined) ? null : "";



        }

        private bool logoff()
        {
            log.Debug("Start");
            if (cookies != null)
            {

                try
                {
                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create((demo) ? "https://fx.rakuten-sec.co.jp/web/logout.action" : "https://fx.rakuten-sec.co.jp/web/logout.action");
                    req.Method = "GET";


                    req.ContentType = "application/x-www-form-urlencoded";
                    req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
                    req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                    req.CookieContainer = cookies;

                    using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                    {
                        log.Error("Log offed");
                    }
                }
                catch (Exception e)
                {
                    log.Error("LOg off error:" + e.Message);
                    return false;
                }
                cookies = null;
            }

            return true;
        }
        private ErrorInfo ConvertToErrorInfo(string message)
        {
            ErrorInfo info = new ErrorInfo();
            string[] items = message.Split(' ');
            int code = OrderResult.ERROR_OTHER;
            _errorToCode.TryGetValue(items[0], out code);
            info.Code = code;
            info.Message = items[1];
            return info;
        }

        public static IReadOnlyDictionary<string, string> ParseQueryString(Uri uri)
        {
            Regex _regex = new Regex(@"[?|&]([\w\.]+)=([^?|^&]+)");
            Match match = _regex.Match(uri.PathAndQuery);
            Dictionary<string, string> paramaters = new Dictionary<string, string>();
            while (match.Success)
            {
                paramaters.Add(match.Groups[1].Value, match.Groups[2].Value);
                match = match.NextMatch();
            }
            return paramaters;
        }
    }
}
