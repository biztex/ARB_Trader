//using PluginBase;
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
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using System.IO.Compression;
using Newtonsoft.Json.Linq;
using System.Collections.Specialized;
using PluginBase;

namespace PluginRAKUTEN_BK
{
    public class Main : PluginBase.CBase, PluginBase.IClient

    {
        log4net.ILog log = log4net.LogManager.GetLogger(System.Reflection.MethodBase.GetCurrentMethod().DeclaringType);

        public  Dictionary<int, string> _idToSymbol = new Dictionary<int, string>();
        public  Dictionary<string, int> _symbolToId = new Dictionary<string, int>();
#pragma warning disable CS0108 // 'Main._demo' は継承されたメンバー 'CBase._demo' を非表示にします。非表示にする場合は、キーワード new を使用してください。
        private bool _demo = true;
#pragma warning restore CS0108 // 'Main._demo' は継承されたメンバー 'CBase._demo' を非表示にします。非表示にする場合は、キーワード new を使用してください。
        private Quote quote = null;
       // public Dictionary<int, int> _lots = new Dictionary<int, int>();
       // public Dictionary<int, int> _sides = new Dictionary<int, int>();
#pragma warning disable CS0649 // フィールド 'Main.heartbeatTimer' は割り当てられません。常に既定値 null を使用します
        private System.Threading.Timer heartbeatTimer;
#pragma warning restore CS0649 // フィールド 'Main.heartbeatTimer' は割り当てられません。常に既定値 null を使用します
        private string pageHash;
        private string flashId;
        private string flashHash;
        private string flashTime;
        private string customerNo;
        private System.Random rand;
        //private long lastorder=0;

        //private string heatbeat;

        public Dictionary<string, int> _errorToCode = new Dictionary<string, int>()
        {
            {"9999",  OrderResult.ERROR_OVERTIME},
            {"386",  OrderResult.ERROR_SLIPPED},
            {"1222",  OrderResult.ERROR_SHORTAGE},
            {"1227",  OrderResult.ERROR_CONCURRENT},
            {"1239",  OrderResult.ERROR_NOPOSISION},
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

            rand = new System.Random(1000);
            ConcurrentTime = 1000;
            RejectedWaitTime = 100;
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
        override
        public string Name
        {
            get
            {
                return "楽天銀行FX";
            }
        }
        override

       public string Prefix
        {
            get
            {
                return "RKTNBK";
            }
        }

        override
        public int HasOption
        {
            get
            {
                return OPTION_MT4;
            }
        }
        override
        public int QuoterId
        {
            get
            {
                return Brokers.RKTNBK | Brokers.OTHER;
            }
        }
        public bool Tradable { get { return false; } }

        override
        protected string Start(List<string> symbols, string id, string password, bool dm, bool closeall, bool dmy)
        {
            log.Info("Start");
            //_lots.Clear();
            //_sides.Clear();
            _dummy = dmy;
            _demo = dm;
            _closeall = closeall;
            quote = new Quote(Host, ID, this);
            if (dm)
            {
                if (!quote.Start(symbols))
                {
                    Host.SetError(Name + "のMT4に接続できませんでした。");
                    log.Error("MT4 Connect Failed");
                    //logoff();
                    return "NC";
                }
            }
            string res = login(id, password);
            if (res != null)
            {
                Host.SetError(Name + "のログインに失敗しました。" + " - " + res);
                log.Error("Login Failed:" + id + "-" + password);
                return "NC";
            }
            Host.AddInfoHistory(Name + "にログインしました。");
            log.Debug("End");
            //lastorder = 0;
            if (!dm)
            {
                quote.StartStream(symbols, cookies, flashId, flashHash, flashTime, customerNo);
            }
            return null;
        }
        override
        public void Stop()
        {
            log.Info("Start");
            if(heartbeatTimer != null)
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
#if !DEMO

        [MethodImpl(MethodImplOptions.Synchronized)]
        public OrderResult QueryNewOrder(string symbol, int lots, int side, int type, int cross, decimal rate, decimal slip, string extra)
        {
            DateTime intime = DateTime.Now;
            log.Debug("Start");
            if (_dummy)
            {
                OrderResult _result = new OrderResult();
                Thread.Sleep(_rand.Next(100, 300));
                _result.Status = OrderResult.STAUS_OK;
                _result.Contracts = new List<ContractInfo>();
                ContractInfo info = new ContractInfo();
                info.Rate = rate;
                info.Lots = lots;
                _result.Contracts.Add(info);
                return _result;
            }
            int sid = _symbolToId[symbol];
            string param = "";
            string url="";
            param += "amount1=" + lots.ToString() + "&";
            param += "selectCurrency=" + _symbolToId[symbol].ToString() + "&";
            param += "slippage=" + slip.ToString() + "&";
            param += "amount2=0&";
            param += "token=" + pageHash + "&";
            param += "selectBuySell=" + (side + 1).ToString() + "&";
            param += "rate=" + rate.ToString() + "&";
            param += "pageHash=" + pageHash + "&";
            //param += "status=COMPLETE& ";
            url = "https://fx.rakuten-bank.co.jp/web/order/open/ajax/asstreaming";
            List<string> result = new List<string>();

            using (HttpWebResponse res = Order2(url, param, symbol, "https://fx.rakuten-bank.co.jp/web/top.action"))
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
                if(result.Count > 0)
                {
                    string line = result[1];
                    JObject opts = JObject.Parse(line);

                    or = new OrderResult();
                    or.Status = (opts.SelectToken("resultFlag").ToString() == "true") ? OrderResult.STAUS_OK : OrderResult.STAUS_ERROR;
                    string res = opts.SelectToken("resultMsg").ToString();
                    if (or.Status == OrderResult.STAUS_OK)
                    {
                        or.Date = DateTime.Now;//
                        or.Contracts = new List<ContractInfo>();
                        ContractInfo con = new ContractInfo();
                        con.Lots = lots;
                       // _lots.Add(sid, con.Lots);
                       //_sides.Add(sid, side);
                        try
                        {
                            string rt = res.Substring(res.IndexOf("レート：") + 4);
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
                    else{
                        or.Status = OrderResult.STAUS_ERROR;
                        or.Error = new List<ErrorInfo>();
                        or.Error.Add(ConvertToErrorInfo("2 " + res));

                    }

                }
                else
                {
                    log.Error("Result None");
                    Debug.WriteLine("Result None");
                    or.Error = new List<ErrorInfo>();
                    or.Error.Add(ConvertToErrorInfo("9999 結果を取得できませんでした。"));

                }
            }
            catch (Exception e)
            {
                log.Error("Result Serialize Error:" + e.Message);
                Debug.WriteLine("Result Serialize Error:" + e.Message);
                if(or.Contracts != null)
                {
                    if (or.Contracts.Count == 0)
                    {
                        ContractInfo con = new ContractInfo();
                        con.Lots = lots;
                        con.Rate = rate;
                        or.Contracts.Add(con);
#pragma warning disable CS0168 // 変数 'x' は宣言されていますが、使用されていません
                        int x;
#pragma warning restore CS0168 // 変数 'x' は宣言されていますが、使用されていません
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
        public OrderResult QueryAllCloseOrder(string symbol, int lots, int side, decimal bidrate, decimal askrate, decimal slip, string extra)
        {
            DateTime intime = DateTime.Now;
            log.Debug("Start");
            if (_dummy)
            {
                OrderResult _result = new OrderResult();
                Thread.Sleep(_rand.Next(100, 300));
                _result.Status = OrderResult.STAUS_OK;
                _result.Contracts = new List<ContractInfo>();
                ContractInfo info = new ContractInfo();
                info.Rate = (side == BUY) ? bidrate : askrate;
                info.Lots = lots;
                _result.Contracts.Add(info);
                return _result;
            }
            int id = _symbolToId[symbol];
            string url = "";
            string token = "";
            string param = "";
            OrderResult or = new OrderResult();

            if (_closeall)
            {
                param += "pageHash=" + pageHash + "&";

                url = "https://fx.rakuten-bank.co.jp/web/order/closeall.action";
                token = GetToken(url, param, "https://fx.rakuten-bank.co.jp/web/top.action");

                param = "selectCurrency=" + _symbolToId[symbol].ToString() + "&";
                param += "status=CONFIRM&";
                param += "token=" + token + "&";
                param += "pageHash=" + pageHash + "&";

                url = "https://fx.rakuten-bank.co.jp/web/order/closeall.action";
                token = GetToken(url, param, "https://fx.rakuten-bank.co.jp/web/order/closeall.action");

                param = "selectCurrency=" + _symbolToId[symbol].ToString() + "&";
                param += "prevPageId=&";
                param += "token=" + token + "&";
                param += "status=COMPLETE&";
                param += "pageHash=" + pageHash + "&";

                url = "https://fx.rakuten-bank.co.jp/web/order/closeall.action";

                List<string> result = new List<string>();

                using (HttpWebResponse res = Order2(url, param, symbol, "https://fx.rakuten-bank.co.jp/web/order/closeall.action"))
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
                try
                {
                    if (result.Count > 0)
                    {
                        or = new OrderResult();
                        or.Status = OrderResult.STAUS_ERROR;
                        foreach (string line in result)
                        {
                            if (line.IndexOf("全決済/完了") >= 0)
                            {
                                or.Status = OrderResult.STAUS_OK;
                                break;
                            }
                            else if (line.IndexOf("決済対象の建玉は存在しません") >= 0)
                            {
                                or.Status = OrderResult.STAUS_ERROR;
                                or.Error = new List<ErrorInfo>();
                                or.Error.Add(ConvertToErrorInfo("1239 決済対象の建玉は存在しません"));
                                break;

                            }
                        }

                        if (or.Status == OrderResult.STAUS_OK)
                        {
                            or.Date = DateTime.Now;
                            //_lots.Remove(id);
                            //_sides.Remove(id);

                            or.Contracts = new List<ContractInfo>();
                            ContractInfo con = new ContractInfo();
                            con.Lots = lots;
                            con.Rate = (side == BUY) ? bidrate : askrate;
                            or.Contracts.Add(con);

                        }
                        else if (or.Error == null)
                        {
                            or.Status = OrderResult.STAUS_ERROR;
                            or.Error = new List<ErrorInfo>();
                            or.Error.Add(ConvertToErrorInfo("9 全決済できませんでした"));
                        }
                    }
                    else
                    {
                        // _lots.Remove(id);
                        log.Error("Result None");
                        Debug.WriteLine("Result None");
                        or.Error = new List<ErrorInfo>();
                        or.Error.Add(ConvertToErrorInfo("9999 結果を取得できませんでした。"));


                    }
                }
                catch (Exception e)
                {
                    //_lots.Remove(id);
                    log.Error("Result Serialize Error:" + e.Message);
                    Debug.WriteLine("Result Serialize Error:" + e.Message);
                }
            }
            else {
                param += "amount1=" + lots.ToString() + "&";
                param += "selectCurrency=" + _symbolToId[symbol].ToString() + "&";
                param += "slippage=" + slip.ToString() + "&";
                param += "amount2=0&";
                param += "token=" + pageHash + "&";
                param += "selectBuySell=" + ((side == BUY) ? "2": "1") + "&";
                param += "rate=" + ((side == BUY) ? bidrate.ToString():askrate.ToString())  + "&";
                param += "pageHash=" + pageHash + "&";
                //param += "status=COMPLETE& ";
                url = "https://fx.rakuten-bank.co.jp/web/order/open/ajax/asstreaming";
                List<string> result = new List<string>();

                using (HttpWebResponse res = Order2(url, param, symbol, "https://fx.rakuten-bank.co.jp/web/top.action"))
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

                try
                {
                    if (result.Count > 0)
                    {
                        string line = result[1];
                        JObject opts = JObject.Parse(line);

                        or = new OrderResult();
                        or.Status = (opts.SelectToken("resultFlag").ToString() == "true") ? OrderResult.STAUS_OK : OrderResult.STAUS_ERROR;
                        string res = opts.SelectToken("resultMsg").ToString();
                        if (or.Status == OrderResult.STAUS_OK)
                        {
                            or.Date = DateTime.Now;//
                            or.Contracts = new List<ContractInfo>();
                            ContractInfo con = new ContractInfo();
                            con.Lots = lots;
                            // _lots.Add(sid, con.Lots);
                            //_sides.Add(sid, side);
                            try
                            {
                                string rt = res.Substring(res.IndexOf("レート：") + 4);
                                rt = rt.Substring(0, rt.IndexOf("で"));
                                con.Rate = decimal.Parse(rt);
                            }
                            catch (Exception e)
                            {
                                con.Rate = (side==BUY)?bidrate:askrate;
                                log.Error("Result rate Error:" + e.Message);
                                Debug.WriteLine("Result rate Error:" + e.Message);
                            }
                            or.Contracts.Add(con);
                        }
                        else
                        {
                            or.Status = OrderResult.STAUS_ERROR;
                            or.Error = new List<ErrorInfo>();
                            or.Error.Add(ConvertToErrorInfo("2 " + res));

                        }

                    }
                    else
                    {
                        log.Error("Result None");
                        Debug.WriteLine("Result None");
                        or.Error = new List<ErrorInfo>();
                        or.Error.Add(ConvertToErrorInfo("9999 結果を取得できませんでした。"));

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
                            con.Rate = (side == BUY) ? bidrate : askrate; ;
                            or.Contracts.Add(con);
                        }

                    }
                }
            }
            return or;
        }

        public HttpWebResponse Order2(string url, string dic, string symbol, string reffer)
        {
            log.Debug("Start");

            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "POST";

            string param = dic;

            byte[] data = Encoding.ASCII.GetBytes(param);

            req.Accept = "*/*";
            req.ContentType = "application/x-www-form-urlencoded";

            WebHeaderCollection col = req.Headers;
            col.Add("Accept-Encoding", "gzip, deflate, br");
            col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
            col.Add("Pragma", "no-cache");
            col.Add("X-Requested-With", "ShockwaveFlash/26.0.0.137");
            col.Add("Origin", "https://fx.rakuten-bank.co.jp");

            req.CachePolicy = new HttpRequestCachePolicy(HttpRequestCacheLevel.NoCacheNoStore);
            req.KeepAlive = true;
            req.Host = "fx.rakuten-bank.co.jp";
            req.Referer = reffer;
            req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";

            req.CookieContainer = cookies;
            //req.CookieContainer.Add(new Uri("https://fx.rakuten-sec.co.jp/"), new System.Net.Cookie("SPEED_HEARTBEAT0", GetCurrentMilli().ToString()));
            req.ContentLength = data.Length;

 
            using (Stream reqStream = req.GetRequestStream())
            {
                reqStream.Write(data, 0, data.Length);
            }
            HttpWebResponse res = (HttpWebResponse)req.GetResponse();
            return res;
        }
#endif
        public string GetToken(string url, string dic, string reffer)
        {
            log.Debug("Start");

            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "POST";

            string param = dic;

            byte[] data = Encoding.ASCII.GetBytes(param);

            req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,image/apng,*/*;q=0.8";
            req.ContentType = "application/x-www-form-urlencoded";

            WebHeaderCollection col = req.Headers;
            col.Add("Accept-Encoding", "gzip, deflate, br");
            col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
            col.Add("Pragma", "no-cache");
            col.Add("Upgrade-Insecure-Requests", "1");
            col.Add("Origin", "https://fx.rakuten-bank.co.jp");

            req.CachePolicy = new HttpRequestCachePolicy(HttpRequestCacheLevel.NoCacheNoStore);
            req.KeepAlive = true;
            req.Host = "fx.rakuten-bank.co.jp";
            req.Referer = reffer;// "https://fx.rakuten-bank.co.jp/web/top.action";
            req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";

            req.CookieContainer = cookies;
            req.ContentLength = data.Length;

            using (Stream reqStream = req.GetRequestStream())
            {
                reqStream.Write(data, 0, data.Length);
            }
            string token = "";
            using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
            {
                using (Stream sr = res.GetResponseStream())
                {
                    Stream s2 = sr;
                    if (res.ContentEncoding.ToLower().Contains("gzip"))
                        s2 = new GZipStream(sr, CompressionMode.Decompress);
                    else if (res.ContentEncoding.ToLower().Contains("deflate"))
                        s2 = new DeflateStream(sr, CompressionMode.Decompress);
                    HtmlAgilityPack.HtmlDocument doc = new HtmlAgilityPack.HtmlDocument();
                    doc.Load(s2);

                    token = doc.DocumentNode.SelectSingleNode("//input[@id='token']").Attributes["value"].Value;

                }



            }
            return token;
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
                //login start
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create("https://fes.rakuten-bank.co.jp/MS/main/RbS?COMMAND=LOGIN&&CurrentPageID=DIRECT_LOGIN_START&GROUP_ID=p086&USER_ID=prak0049");
                req.Method = "GET";
                req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                WebHeaderCollection col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                col.Add("Upgrade-Insecure-Requests", "1");
                req.Host = "fes.rakuten-bank.co.jp";
                //req.Referer = (_demo) ? "https://www.rakuten-sec.co.jp/web/fx/?l-id=product-nav_fx" : "https://www.rakuten-sec.co.jp/web/fx/?l-id=product-nav_fx";
                req.CookieContainer = cookies;

                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                {
                    log.Debug("res:" + res.StatusDescription);
                }

                //login 
                req = (HttpWebRequest)WebRequest.Create("https://fes.rakuten-bank.co.jp//MS/main/fcs/rb/fes/jsp/mainservice/Affiliation/DirectLogin/Login/DirectLogin.jsp");
                req.Method = "POST";

                string param = "";
                var dic = new Dictionary<string, string>();
                dic[HttpUtility.UrlEncode("LOGIN:USER_ID")] = id;
                dic[HttpUtility.UrlEncode("LOGIN:LOGIN_PASSWORD")] = pass;
                dic[HttpUtility.UrlEncode("LOGIN:_idJsp87")] = HttpUtility.UrlEncode("ログイン");// "%83%8D%83O%83C%83%93";
                dic["LOGIN_SUBMIT"] = "1";
                dic["jsf_sequence"] = "1";
                dic[HttpUtility.UrlEncode("LOGIN:_link_hidden_")] = "";

                foreach (string key in dic.Keys)
                    param += String.Format("{0}={1}&", key, dic[key]);

                byte[] data = Encoding.ASCII.GetBytes(param);


                req.ContentType = "application/x-www-form-urlencoded";
                req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                col.Add("Upgrade-Insecure-Requests", "1");
                col.Add("Origin", "https://fes.rakuten-bank.co.jp");
                req.Host = "fes.rakuten-bank.co.jp";
                req.Referer = "https://fes.rakuten-bank.co.jp/MS/main/RbS?COMMAND=LOGIN&&CurrentPageID=DIRECT_LOGIN_START&GROUP_ID=p086&USER_ID=prak0049";
                req.CookieContainer = cookies;
                req.ContentLength = data.Length;

                using (Stream reqStream = req.GetRequestStream())
                    reqStream.Write(data, 0, data.Length);

                string token = "";
                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                {
                    log.Debug("res:" + res.StatusDescription);
                    Debug.WriteLine("res:" + res.StatusDescription);
#pragma warning disable CS0219 // 変数 'text' は割り当てられていますが、その値は使用されていません
                    string text = "";
#pragma warning restore CS0219 // 変数 'text' は割り当てられていますが、その値は使用されていません
                    using (Stream sr = res.GetResponseStream())
                    {
                        Stream s2 = sr;
                        if (res.ContentEncoding.ToLower().Contains("gzip"))
                            s2 = new GZipStream(sr, CompressionMode.Decompress);
                        else if (res.ContentEncoding.ToLower().Contains("deflate"))
                            s2 = new DeflateStream(sr, CompressionMode.Decompress);
                        HtmlAgilityPack.HtmlDocument doc = new HtmlAgilityPack.HtmlDocument();
                        doc.Load(s2);
                        while (true)
                        {
                            try
                            {
                                string secword = doc.DocumentNode.SelectSingleNode("//input[@name='INPUT_FORM:SECRET_WORD']").Attributes["id"].Value;
                                return "合言葉を要求されました";
                            }
                            catch (Exception)
                            {
                                break;
                            }
                        }
                        token = doc.DocumentNode.SelectSingleNode("//input[@id='form:TOKEN']").Attributes["value"].Value;
                    }
                }

                req = (HttpWebRequest)WebRequest.Create("https://fes.rakuten-bank.co.jp/MS/main/fcs/rb/fes/jsp/mainservice/Affiliation/DirectLogin/Login/WaitDirectLoginStart.jsp");
                req.Method = "POST";

                param = "";
                dic = new Dictionary<string, string>();
                dic[ HttpUtility.UrlEncode("form:TOKEN")] = token;
                dic["form_SUBMIT"] = "1";
                dic["jsf_sequence"] = "2";
                dic[HttpUtility.UrlEncode("form:_link_hidden_")] = HttpUtility.UrlEncode("form:Execute");

                foreach (string key in dic.Keys)
                    param += String.Format("{0}={1}&", key, dic[key]);

                data = Encoding.ASCII.GetBytes(param);


                req.ContentType = "application/x-www-form-urlencoded";
                req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                col.Add("Upgrade-Insecure-Requests", "1");
                col.Add("Origin", "https://fes.rakuten-bank.co.jp");
                req.Host = "fes.rakuten-bank.co.jp";
                req.Referer = "https://fes.rakuten-bank.co.jp/MS/main/fcs/rb/fes/jsp/mainservice/Affiliation/DirectLogin/Login/DirectLogin.jsp";
                req.CookieContainer = cookies;
                req.ContentLength = data.Length;

                using (Stream reqStream = req.GetRequestStream())
                    reqStream.Write(data, 0, data.Length);

                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                {
                    log.Debug("res:" + res.StatusDescription);
                    using (Stream sr = res.GetResponseStream())
                    {
                        Stream s2 = sr;
                        if (res.ContentEncoding.ToLower().Contains("gzip"))
                            s2 = new GZipStream(sr, CompressionMode.Decompress);
                        else if (res.ContentEncoding.ToLower().Contains("deflate"))
                            s2 = new DeflateStream(sr, CompressionMode.Decompress);
                        HtmlAgilityPack.HtmlDocument doc = new HtmlAgilityPack.HtmlDocument();
                        doc.Load(s2);

                    }
                }
                //get logindigest
                req = (HttpWebRequest)WebRequest.Create("https://fes.rakuten-bank.co.jp/MS/main/gns?COMMAND=OTC_FOREIGN_EXCHANGE_SSO_START&&CurrentPageID=HEADER_FOOTER_LINK");
                req.Method = "GET";
                req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                col.Add("Upgrade-Insecure-Requests", "1");
                col.Add("Origin", "https://fes.rakuten-bank.co.jp");
                req.Host = "fes.rakuten-bank.co.jp";
                req.Referer = "https://fes.rakuten-bank.co.jp/MS/main/fcs/rb/fes/jsp/mainservice/Affiliation/DirectLogin/Login/WaitDirectLoginStart.jsp";
                req.CookieContainer = cookies;
                string logindigest = null;
                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                {
                    using (Stream sr = res.GetResponseStream())
                    {
                        Stream s2 = sr;
                        if (res.ContentEncoding.ToLower().Contains("gzip"))
                            s2 = new GZipStream(sr, CompressionMode.Decompress);
                        else if (res.ContentEncoding.ToLower().Contains("deflate"))
                            s2 = new DeflateStream(sr, CompressionMode.Decompress);
                        HtmlAgilityPack.HtmlDocument doc = new HtmlAgilityPack.HtmlDocument();
                        doc.Load(s2);

                        logindigest = doc.DocumentNode.SelectSingleNode("//input[@id='logindigest']").Attributes["value"].Value;

                    }



                }




               

                //Sheamless login
                string url= "https://rakuten.112.2o7.net/b/ss/rakutenbankprod,rakutenglobalprod/1/H.22.1/s27489694475696";
                NameValueCollection query = System.Web.HttpUtility.ParseQueryString(string.Empty);

                query["AQB"] = "1";
                query["ndh"] = "1";
                query["t"] = "1/7/2017 16:51:34 2 -540";
                query["ce"] = "UTF-8";
                query["ns"] = "rakuten";
                query["cdp"] = "3";
                query["pageName"] = "[FES]mainservice:OTCForeignExchange:Menu:SingleSignOn:OTCForeignExchangeSsoAutoTransition";
                query["g"] = "https://fes.rakuten-bank.co.jp/MS/main/gns?COMMAND=OTC_FOREIGN_EXCHANGE_SSO_START&&CurrentPageID=HEADER_FOOTER_LINK";
                query["r"] = "https://fes.rakuten-bank.co.jp/MS/main/fcs/rb/fes/jsp/mainservice/Affiliation/DirectLogin/Login/WaitDirectLoginStart.jsp";
                query["cc"] = "JPY";
                query["ch"] = "[FES]mainservice:OTCForeignExchange";
                query["server"] = "fes.rakuten-bank.co.jp";
                query["events"] = "event22,event72";
                query["c1"] = "[FES]mainservice:OTCForeignExchange:Menu:SingleSignOn:OTCForeignExchangeSsoAutoTransition";
                query["v1"] = "[FES]mainservice:OTCForeignExchange:Menu:SingleSignOn:OTCForeignExchangeSsoAutoTransition";
                query["h1"] = "[FES]mainservice:OTCForeignExchange:Menu:SingleSignOn:OTCForeignExchangeSsoAutoTransition";
                query["c2"] = "[FES]mainservice:Affiliation:DirectLogin:Login:DirectLogin";
                query["c3"] = "100|0";
                query["c14"] = "2";
                query["v14"] = "2";
                query["c19"] = "[FES]mainservice:OTCForeignExchange:Menu:SingleSignOn:OTCForeignExchangeSsoAutoTransition";
                query["v19"] = "[FES]mainservice:OTCForeignExchange:Menu:SingleSignOn:OTCForeignExchangeSsoAutoTransition";
                query["c20"] = "/main/rb/fes/jsp/mainservice/OTCForeignExchange/Menu/SingleSignOn/OTCForeignExchangeSsoAutoTransition.jsp";
                query["c22"] = "Repeat";
                query["v22"] = "Repeat";
                query["c28"] = "4:00PM";
                query["v28"] = "4:00PM";
                query["c29"] = "Tuesday";
                query["v29"] = "Tuesday";
                query["c30"] = "Tuesday4:00PM";
                query["v30"] = "Tuesday4:00PM";
                query["v31"] = "D=User-Agent";
                query["c41"] = "[FES]mainservice:OTCForeignExchange:Menu:SingleSignOn:OTCForeignExchangeSsoAutoTransition";
                query["c42"] = "[FES]mainservice:OTCForeignExchange:Menu:SingleSignOn:OTCForeignExchangeSsoAutoTransition";
                query["c43"] = "[FES]mainservice:OTCForeignExchange:Menu:SingleSignOn:OTCForeignExchangeSsoAutoTransition";
                query["c49"] = "D=g";
                query["v49"] = "bank:account:entry";
                query["c50"] = "bank";
                query["c61"] = "PC";
                query["v61"] = "D=c61";
                query["c62"] = "Chrome";
                query["v62"] = "D=c62";
                query["c63"] = "D=User-Agent";
                query["v63"] = "D=User-Agent";
                query["c69"] = "0.047";
                query["c70"] = "H.22.1-1.20130318";
                query["s"] = "1920x1080";
                query["c"] = "24";
                query["j"] = "1.6";
                query["v"] = "N";
                query["k"] = "Y";
                query["bw"] = "467";
                query["bh"] = "901";
                query["p"] = "Widevine Content Decryption Module;Shockwave Flash;Chrome PDF Viewer;Native Client;";
                query["u"] = "rakutenbankprod";
                query["pid"] = "[FES]mainservice:Affiliation:DirectLogin:Login:DirectLogin";
                query["pidt"] = "1";
                query["oid"] = "functiononclick(event){clear_LOGIN();}";
                query["oidt"] = "2";
                query["ot"] = "SUBMIT";
                query["u"] = "0";
                query["AQE"] = "1";


                url += "?"+query.ToString();
                req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "GET";
                req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                col.Add("Upgrade-Insecure-Requests", "1");
                col.Add("Origin", "https://fes.rakuten-bank.co.jp");
                req.Host = "rakuten.112.2o7.net";
                req.Referer = "https://fes.rakuten-bank.co.jp/MS/main/gns?COMMAND=OTC_FOREIGN_EXCHANGE_SSO_START&&CurrentPageID=HEADER_FOOTER_LINK";
                req.CookieContainer = cookies;
                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                {
                    using (Stream sr = res.GetResponseStream())
                    {
                        Stream s2 = sr;
                        if (res.ContentEncoding.ToLower().Contains("gzip"))
                            s2 = new GZipStream(sr, CompressionMode.Decompress);
                        else if (res.ContentEncoding.ToLower().Contains("deflate"))
                            s2 = new DeflateStream(sr, CompressionMode.Decompress);
                        HtmlAgilityPack.HtmlDocument doc = new HtmlAgilityPack.HtmlDocument();
                        doc.Load(s2);


                    }



                }

                /*
                //Sheamless login
                url = "https://rd.rakuten.co.jp/p";
                query = System.Web.HttpUtility.ParseQueryString(string.Empty);

                query["i"] = "6.3005.0";
                query["n"] = "bank";
                query["l"] = "bank";
                query["r"] = "https://fes.rakuten-bank.co.jp/MS/main/fcs/rb/fes/jsp/mainservice/Affiliation/DirectLogin/Login/WaitDirectLoginStar";
                query["r"] = "jsp";
                query["c"] = "1321640384067.9446";


                url += "?" + query.ToString();
                req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "GET";
                *///req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
                /*req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                req.Host = "rd.rakuten.co.jp";
                req.Referer = "https://fes.rakuten-bank.co.jp/MS/main/gns?COMMAND=OTC_FOREIGN_EXCHANGE_SSO_START&&CurrentPageID=HEADER_FOOTER_LINK";
                req.CookieContainer = cookies;
                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                {
                    using (Stream sr = res.GetResponseStream())
                    {
                        Stream s2 = sr;
                        if (res.ContentEncoding.ToLower().Contains("gzip"))
                            s2 = new GZipStream(sr, CompressionMode.Decompress);
                        else if (res.ContentEncoding.ToLower().Contains("deflate"))
                            s2 = new DeflateStream(sr, CompressionMode.Decompress);
                        HtmlAgilityPack.HtmlDocument doc = new HtmlAgilityPack.HtmlDocument();
                        doc.Load(s2);


                    }



                } */

                //data request
                req = (HttpWebRequest)WebRequest.Create("https://fx.rakuten-bank.co.jp/web/webMainLogin.action");
                req.Method = "POST";

                param = "";
                dic = new Dictionary<string, string>();
                dic["logindigest"] = logindigest;
                dic["fwdId"] = "FXWS_LOGIN_HOME";

                foreach (string key in dic.Keys)
                    param += String.Format("{0}={1}&", key, dic[key]);

                data = Encoding.ASCII.GetBytes(param);
                req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                req.ContentType = "application/x-www-form-urlencoded";
                req.KeepAlive = true;
                //req.AllowAutoRedirect = false;

                col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                col.Add("Upgrade-Insecure-Requests", "1");
                col.Add("Origin", "https://fes.rakuten-bank.co.jp");
                req.Host = "fx.rakuten-bank.co.jp";
                req.Referer = "https://fes.rakuten-bank.co.jp/MS/main/gns?COMMAND=OTC_FOREIGN_EXCHANGE_SSO_START&&CurrentPageID=HEADER_FOOTER_LINK";
                req.CookieContainer = cookies;
                req.ContentLength = data.Length;

                using (Stream reqStream = req.GetRequestStream())
                    reqStream.Write(data, 0, data.Length);

                //string location = "";
                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                {
                    log.Debug("res:" + res.StatusDescription);

                    using (Stream sr = res.GetResponseStream())
                    {
                        Stream s2 = sr;
                        if (res.ContentEncoding.ToLower().Contains("gzip"))
                            s2 = new GZipStream(sr, CompressionMode.Decompress);
                        else if (res.ContentEncoding.ToLower().Contains("deflate"))
                            s2 = new DeflateStream(sr, CompressionMode.Decompress);
                        HtmlAgilityPack.HtmlDocument doc = new HtmlAgilityPack.HtmlDocument();
                        doc.Load(s2);

                        pageHash = doc.DocumentNode.SelectSingleNode("//input[@id='pageHash']").Attributes["value"].Value;
                        flashId = doc.DocumentNode.SelectSingleNode("//input[@id='flashWindowId']").Attributes["value"].Value;
                        flashHash = doc.DocumentNode.SelectSingleNode("//input[@id='flashHash']").Attributes["value"].Value;
                        flashTime = doc.DocumentNode.SelectSingleNode("//input[@id='flashHashTime']").Attributes["value"].Value;
                        customerNo = doc.DocumentNode.SelectSingleNode("//input[@id='customerNo']").Attributes["value"].Value;
                        //location = res.Headers.Get("location");
                    }

                    url = "https://fx.rakuten-bank.co.jp/web/";

                    CookieCollection cc2 = cookies.GetCookies(new Uri(url));
                    foreach (System.Net.Cookie cookie in cc2)
                    {
                        string cn = "JSESSIONID";
                        if (cookie.Name == cn)
                        {
                            logined = true;
                            log.Debug("Found JSESSIONID:" + cookie.Value);

                            break;
                        }
                    }

                }
               
                //get logindigest
                req = (HttpWebRequest)WebRequest.Create("https://fx.rakuten-bank.co.jp/web/order/open/asstreaming.action");
                req.Method = "POST";
                param = "";
                dic = new Dictionary<string, string>();
                dic["pageHash"] = pageHash;

                foreach (string key in dic.Keys)
                    param += String.Format("{0}={1}&", key, dic[key]);

                data = Encoding.ASCII.GetBytes(param);
                req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                req.ContentType = "application/x-www-form-urlencoded";
                req.KeepAlive = true;
                //req.AllowAutoRedirect = false;

                col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                col.Add("Upgrade-Insecure-Requests", "1");
                col.Add("Origin", "https://fes.rakuten-bank.co.jp");
                req.Host = "fx.rakuten-bank.co.jp";
                req.Referer = "https://fx.rakuten-bank.co.jp/web/top.action";
                req.CookieContainer = cookies;
                req.ContentLength = data.Length;

                using (Stream reqStream = req.GetRequestStream())
                    reqStream.Write(data, 0, data.Length);

                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                {
                    using (Stream sr = res.GetResponseStream())
                    {
                        Stream s2 = sr;
                        if (res.ContentEncoding.ToLower().Contains("gzip"))
                            s2 = new GZipStream(sr, CompressionMode.Decompress);
                        else if (res.ContentEncoding.ToLower().Contains("deflate"))
                            s2 = new DeflateStream(sr, CompressionMode.Decompress);
                        HtmlAgilityPack.HtmlDocument doc = new HtmlAgilityPack.HtmlDocument();
                        doc.Load(s2);

                        
                    }


                }
                

            }
            catch (Exception e)
            {
                log.Error("LOg off error:" + e.Message);

            }
            log.Debug("End");
            if (logined)
            {
                //heartbeatTimer = new System.Threading.Timer(heartbeatProc, null, 0, 500);

            }
            return (logined) ? null : "";



        }
        [MethodImpl(MethodImplOptions.Synchronized)]
        private void heartbeatProc(object obj)
        {
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create((_demo) ? "https://fx.rakuten-bank.co.jp/api/APIGetASSpeedData?tkt=1" : "https://fx.rakuten-sec.co.jp/api/APIGetASSpeedData?tkt=1");
                req.Method = "GET";

                req.ContentType = "application/x-www-form-urlencoded"; 
                 req.Accept = "text/plain,*/*;q=0.8";
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                WebHeaderCollection col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                col.Add("Upgrade-Insecure-Requests", "1");
                req.Host = "fx.rakuten-sec.co.jp" ;
                req.Referer = "https://fx.rakuten-bank.co.jp/web/PIATT/RunSpeed0.html?1.2";
                req.CookieContainer = cookies;

                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                {

                    /*List<string> text = new List<string>();
                    using (Stream resStream = res.GetResponseStream())
                    using (var reader = new StreamReader(resStream, Encoding.GetEncoding("UTF-8")))
                    {
                        text.Add(reader.ReadToEnd());
                    } */
                    //string[] items = text[0].Split

                }
            }catch(Exception e)
            {
                log.Error("LOg off error:" + e.Message);

            }
        }

        private bool logoff()
        {
            log.Debug("Start");
            if (cookies != null)
            {

                try
                {
                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create("https://fx.rakuten-bank.co.jp/web/logout.action");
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
            log.Info("erroe:" + message);
            ErrorInfo info = new ErrorInfo();
            string[] items = message.Split(' ');
            int code = OrderResult.ERROR_OTHER;
            //if (message.IndexOf("スリッページ範囲を超えました")>0)
            //{
               // info.Code = OrderResult.ERROR_SLIPPED;
            //}
            //else
            //{
                _errorToCode.TryGetValue(items[0], out code);
                info.Code = code;
            //}
            info.Message = items[1];
            return info;
        }
 

    }
}
