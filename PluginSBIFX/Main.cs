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
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using System.Net.Security;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using System.IO.Compression;

namespace PluginSBIFX
{
    public class Main : PluginBase.CBase, PluginBase.IClient

    {
        log4net.ILog log = log4net.LogManager.GetLogger(System.Reflection.MethodBase.GetCurrentMethod().DeclaringType);

        public Dictionary<int, string> _idToSymbol = new Dictionary<int, string>();
        public Dictionary<string, int> _symbolToId = new Dictionary<string, int>();
        public Dictionary<string, int> _symbolToLots = new Dictionary<string, int>();
#pragma warning disable CS0108 // 'Main._demo' は継承されたメンバー 'CBase._demo' を非表示にします。非表示にする場合は、キーワード new を使用してください。
        private bool _demo = true;
#pragma warning restore CS0108 // 'Main._demo' は継承されたメンバー 'CBase._demo' を非表示にします。非表示にする場合は、キーワード new を使用してください。
        private Quote quote = null;
        //public Dictionary<int, int> _lots = new Dictionary<int, int>();
        //public Dictionary<int, int> _sides = new Dictionary<int, int>();
#pragma warning disable CS0649 // フィールド 'Main.heartbeatTimer' は割り当てられません。常に既定値 null を使用します
        private System.Threading.Timer heartbeatTimer;
#pragma warning restore CS0649 // フィールド 'Main.heartbeatTimer' は割り当てられません。常に既定値 null を使用します
        private string sesn;
        private System.Random rand;
        //private long lastorder=0;

        //private string heatbeat;

        public Dictionary<string, int> _errorToCode = new Dictionary<string, int>()
        {
                    {"約定できません",  OrderResult.ERROR_SLIPPED},
                    {"許容スリッページ値を乖離",  OrderResult.ERROR_SLIPPED},
                    {"証拠金が不足",  OrderResult.ERROR_SHORTAGE},
                    {"建玉がありません",  OrderResult.ERROR_NOPOSISION},
                    {"ダブルクリック",  OrderResult.ERROR_CONCURRENT},
                    {"総建玉限度金額を超える注文",  OrderResult.ERROR_REJECTED},
                    {"約定情報を取得できません",  OrderResult.ERROR_OVERTIME},
                    {"結果を取得できません",  OrderResult.ERROR_OVERTIME}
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
                return "SBIFXトレード";
            }
        }
        override

        public string Prefix
        {
            get
            {
                return "SBIFX";
            }
        }
        override
       public int QuoterId
        {
            get
            {
                return Brokers.SBIFX | Brokers.OTHER;
            }
        }
        virtual
#pragma warning disable CS0114 // 'Main.SlipDigit' は継承されたメンバー 'CBase.SlipDigit' を非表示にします。現在のメンバーでその実装をオーバーライドするには、override キーワードを追加してください。オーバーライドしない場合は、new キーワードを追加してください。
        public int SlipDigit
#pragma warning restore CS0114 // 'Main.SlipDigit' は継承されたメンバー 'CBase.SlipDigit' を非表示にします。現在のメンバーでその実装をオーバーライドするには、override キーワードを追加してください。オーバーライドしない場合は、new キーワードを追加してください。
        {
            get
            {
                return 1;
            }
        }
        override
        public int RateBase
        {
            get
            {
                return 1000;
            }
        }

        public bool Tradable { get { return false; } }
        override
        protected string Start(List<string> symbols, string id, string password, bool dm, bool closeall, bool dmy)
        {
            log.Info("Start");
            // _lots.Clear();
            // _sides.Clear();
            _dummy = dmy;
            quote = new Quote(Host, ID,this);
            _closeall = closeall;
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
                return res;
            }
            Host.AddInfoHistory(Name + "にログインしました。");
            quote.StartStream(symbols, cookies);

            log.Debug("End");
            //lastorder = 0;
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
                quote.StopStream();
            }
            quote = null;
            logoff();
            Debug.WriteLine("Stoped");
        }
#if !DEMO
        override
        public bool IsSafetyDiff(string symbol, int lots, decimal ask, decimal bid, decimal diff)
        {
            int lots0;
            if(!_symbolToLots.TryGetValue(symbol, out lots0))
            {
                _symbolToLots.Add(symbol, lots);
            }else if (lots0 != lots)
            {
                _symbolToLots[symbol]= lots;
            }
            return ask - bid <= diff;
        }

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
            string url;
            param += "CURID=" + symbol + "&";
            param += "BS=" + side.ToString() + "&";
            param += "AMOUNT=" + (lots * 1000).ToString() + "&";
            //param += "AMOUNT=" + (lots * 10000).ToString() + "&";
            param += "EXECUTE=1&";
            param += "PRICE=" + rate.ToString() + "&";
            param += "SLIPPAGE=" + ((int)(slip * 100)).ToString() + "&";
            param += "ORDERTYPE=4&";
            //param += "DIR=2&";
            //param += "AUTOSETTLE=1&";
            param += "SESN="+sesn + "&";
            param += $"GUID=OpenOrderMarket_{Main.getGuid()}&";
            //log.Debug("param=" + param);
            url = "https://trade.sbifxt.co.jp/api_fxt/HttpApi/OpenOrderMarket.aspx";
            List<string> result = new List<string>();
            using (HttpWebResponse res = Order2(url, param, symbol))
            {

                try
                {
                    using (Stream resStream = res.GetResponseStream())
                    using (StreamReader reader = new StreamReader(resStream, Encoding.GetEncoding("shift_jis")))
                    {
                        while (!reader.EndOfStream)
                        {
                            string line = reader.ReadLine();
                            result.Add(line);// reader.ReadLine());
                            log.Info("line=" + line);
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
                    or.Status = int.Parse(items[1]);
                    if (or.Status == OrderResult.STAUS_OK)
                    {
                        or.Date = DateTime.ParseExact(items[3],
                                           "yyyyMMddHHmmss", CultureInfo.InvariantCulture);

                        or.Contracts = new List<ContractInfo>();
                        ContractInfo con = new ContractInfo();
                        con.Lots = lots;
                        //_lots.Add(sid, con.Lots);
                        // _sides.Add(sid, side);

                        string ordernum = items[4];
                        try
                        {
                            con.Rate = decimal.Parse(items[8]);
                        }
                        catch (Exception e)
                        {
                            con.Rate = rate;
                            log.Error("Result rate Error:" + e.Message);
                            Debug.WriteLine("Result rate Error:" + e.Message);
                        }
                        or.Contracts.Add(con);
                        Thread.Sleep(200);
                        int ret = IsPositioned(ref or, ordernum);
                        if(ret!= 0)
                        {

                            if (ret == 3)
                            {
                                Host.SetErrorAndRestart(Name + "問題が発生したため再接続します", 10);

                            }
                            or.Contracts.Clear();
 
                        }
                    }
                    else
                    {
                        or.Status = OrderResult.STAUS_ERROR;
                        or.Error = new List<ErrorInfo>();
                        //int code = OrderResult.ERROR_OTHER;
                        if (items[2].Contains("セッションタイムアウト"))
                        {
                            Host.SetErrorAndRestart(Name + "問題が発生したため再接続します", 10);
                        }
                        or.Error.Add(ConvertToErrorInfo(items[2]));
                    }
                }
                else
                {
                    log.Error("Result None");
                    Debug.WriteLine("Result None");
                    or.Error = new List<ErrorInfo>();
                    or.Error.Add(ConvertToErrorInfo("結果を取得できませんでした。"));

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
                        /*if (_lots.TryGetValue(sid, out x))
                        {
                            _lots.Remove(sid);
                        }
                        _lots.Add(sid, con.Lots);
                        if (_sides.TryGetValue(sid, out x))
                        {
                            _sides.Remove(sid);
                        }
                        _sides.Add(sid, side);*/
                    }

                }
            }
            if (or != null && or.Status == OrderResult.STAUS_ERROR)
            {
                if (or.Error[0].Code == OrderResult.ERROR_REJECTED)
                {
                    doPay();
                }
            }
            return or;
        }
        public int IsPositioned(ref OrderResult or, string ordernum)
        {
            log.Debug("Start");
            string param = "";
            string url;
            param += "STARTCOUNT=0&";
            param += "COUNT=11&";
            param += "SESN=" + sesn + "&";
            param += $"GUID=RefPositionList_{Main.getGuid()}&";
            param += "request=null";
            url = "https://trade.sbifxt.co.jp/api_fxt/HttpApi/RefPositionList.aspx?"+param;
            bool error = false;
            int miss= 0;
            while (miss++ < 10)
            {
                error = false;
                try
                {
                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                    req.Method = "GET";
                    req.Accept = "text/plain, */*; q=0.01text/plain, */*; q=0.01";
                    req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                    WebHeaderCollection col = req.Headers;
                    col.Add("Accept-Encoding", "gzip, deflate, br");
                    col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                    col.Add("X-Requested-With", "XMLHttpRequest");
                    req.Host = "trade.sbifxt.co.jp";
                    req.Referer = "https://trade.sbifxt.co.jp/aweb/home.jsp";
                    req.CookieContainer = cookies;
                    List<string> result = new List<string>();
                    using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                    {

                        try
                        {
                            using (Stream resStream = res.GetResponseStream())
                            using (StreamReader reader = new StreamReader(resStream, Encoding.GetEncoding("shift_jis")))
                            {
                                while (!reader.EndOfStream)
                                {
                                    string line = reader.ReadLine();
                                    result.Add(line);// reader.ReadLine());
                                    log.Info("line=" + line);
                                }
                            }
                        }
                        catch (Exception e)
                        {
                            log.Error("Result Error:" + e.Message);
                            Debug.WriteLine("Result Error:" + e.Message);
                            error = true;
                        }
                    }
                    if (result.Count > 0)
                    {
                        string line = result[0];
                        string[] items = line.Split('\t');
                        or.Status = int.Parse(items[1]);
                        if (or.Status == OrderResult.STAUS_OK)
                        {
                            int count = int.Parse(result[1]);
                            for (int i = 0; i < count; i++) { 
                                string[] items2 = result[2+i].Split('\t');
                                if (string.IsNullOrEmpty(ordernum) || items2[7] == ordernum)
                                {
                                    return 0;
                                }
                            }

                        }
                        else
                        {
                            if (items[2].IndexOf("セッションタイムアウト") >= 0)
                            {
                                or.Status = OrderResult.STAUS_ERROR;
                                or.Error = new List<ErrorInfo>();
                                or.Error.Add(ConvertToErrorInfo("タイムアウトが発生しました。"));
                                log.Error("get position error time out");
                                return 3;
                            }
                            else if (items[2].IndexOf("セッションエラー") >= 0)
                            {
                                or.Status = OrderResult.STAUS_ERROR;
                                or.Error = new List<ErrorInfo>();
                                or.Error.Add(ConvertToErrorInfo("接続が切れました。"));
                                log.Error("get position error time out");
                                return 3;
                            }
                        }
                    }
                }catch(Exception e)
                {
                    log.Error(e.Message);
                    Console.WriteLine(e.Message);
                    error = true;
                }
                Thread.Sleep(500);
            }
            or.Status = OrderResult.STAUS_ERROR;
            or.Error = new List<ErrorInfo>();
            if (ordernum == null)
            {
                or.Error.Add(ConvertToErrorInfo("決済すべき建玉がありませんでした。"));
            }
            else if(error)
            {
                or.Error.Add(ConvertToErrorInfo("約定情報を取得できませんでした。"));
            }
            else
            {
                or.Error.Add(ConvertToErrorInfo("約定できませんでした。"));
            }
            log.Error("get position error");
            Debug.WriteLine("get position error");
            return 1;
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
            OrderResult or = new OrderResult();
            int ret = IsPositioned(ref or, null);
            if (ret != 0)
            {
                if (ret == 3)
                {
                    Host.SetErrorAndRestart(Name + "通信に問題が発生して建玉を確認できませんでいた", 10);

                }
                return or;
            }
            //int lot = 0;
            //_lots.TryGetValue(id, out lot);
            //int side = 0;
            //_sides.TryGetValue(id, out side);
            string url = "";
            string param = "";
            param += "CURID=" + symbol + "&";
            param += "BS=" + ((side == BUY) ? "1" : "0") + "&";
            param += "AMOUNT=" + (lots * 1000).ToString() + "&";
            //param += "AMOUNT=" + (lots * 10000).ToString() + "&";
            param += "EXECUTE=1&";
            param += "PRICE=" + ((side == BUY) ? bidrate.ToString() : askrate.ToString()) + "&";
            param += "SLIPPAGE=" + ((int)(slip * 100)).ToString() + "&";
            param += "ORDERTYPE=2&";
            param += "DIR=2&";
            param += "AUTOCANCEL=1&";
            param += "AUTOCANCELSORTORDER=1&";
            param += "AUTOSETTLE=1&";
            param += "SESN=" + sesn + "&";
            param += $"GUID=CloseOrderLumpMarket_{Main.getGuid()}&";
            url = "https://trade.sbifxt.co.jp/api_fxt/HttpApi/CloseOrderLumpMarket.aspx";
            List<string> result = new List<string>();

            using (HttpWebResponse res = Order2(url, param, symbol))
            {

                try
                {
                    using (Stream resStream = res.GetResponseStream())
                    using (var reader = new StreamReader(resStream, Encoding.GetEncoding("shift_jis")))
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
                    string line = result[0];
                    string[] items = line.Split('\t');
                    or = new OrderResult();
                    or.Status = int.Parse(items[1]);
                    if (or.Status == OrderResult.STAUS_OK)
                    {
                        or.Date = DateTime.ParseExact(items[3],
                                           "yyyyMMddHHmmss", CultureInfo.InvariantCulture);

                        //_lots.Remove(id);
                        //_sides.Remove(id);

                        or.Contracts = new List<ContractInfo>();
                        ContractInfo con = new ContractInfo();
                        con.Lots = lots;
                        try
                        {
                            con.Rate = decimal.Parse(items[8]);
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
                        //int code = OrderResult.ERROR_OTHER;
                        if (items[2].Contains("セッションタイムアウト"))
                        {
                            Host.SetErrorAndRestart(Name + "問題が発生したため再接続します", 10);
                        }
                        or.Error.Add(ConvertToErrorInfo(items[2]));
                    }
                }
                else
                {
                    //_lots.Remove(id);
                    log.Error("Result None");
                    Debug.WriteLine("Result None");
                    or.Error = new List<ErrorInfo>();
                    or.Error.Add(ConvertToErrorInfo("結果を取得できませんでした。"));

                }
            }
            catch (Exception e)
            {
                //_lots.Remove(id);
                log.Error("Result Serialize Error:" + e.Message);
                Debug.WriteLine("Result Serialize Error:" + e.Message);
            }
            if (or != null && or.Status == OrderResult.STAUS_ERROR)
            {
                if (or.Error[0].Code == OrderResult.ERROR_REJECTED)
                {
                    doPay();
                }
            }
            return or;
        }

        public HttpWebResponse Order2(string url, string dic, string symbol)
        {
            log.Debug("Start");

            url += "?" + dic;
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "GET";
            req.Accept = "*/*";
            WebHeaderCollection col = req.Headers;
            col.Add("Accept-Encoding", "gzip, deflate, br");
            col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
            col.Add("Origin", "https://trade.sbifxt.co.jp");
            col.Add("Pragma", "no-cache");
            col.Add("X-Requested-With", "ShockwaveFlash/26.0.0.151");

            req.CachePolicy = new HttpRequestCachePolicy(HttpRequestCacheLevel.NoCacheNoStore);
            req.KeepAlive = true;
            req.Host = "trade.sbifxt.co.jp";
            req.Referer = "https://trade.sbifxt.co.jp/aweb/home.jsp";
            req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";

            req.CookieContainer = cookies;
 
            HttpWebResponse res = (HttpWebResponse)req.GetResponse();
            return res;
        }
#endif
        // 信頼できないSSL証明書を「問題なし」にするメソッド
        private bool OnRemoteCertificateValidationCallback(
          Object sender,
          X509Certificate certificate,
          X509Chain chain,
          SslPolicyErrors sslPolicyErrors)
        {
            return true;  // 「SSL証明書の使用は問題なし」と示す
        }

        private void doPay()
        {
            //return;//
            try
            {
                Thread.Sleep(3000);
                //login 
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create("https://trade.sbifxt.co.jp/aweb/wd.jsp?tab=WdRequest");
                req.Method = "GET";

                req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                req.KeepAlive = true;
                //req.CachePolicy = new HttpRequestCachePolicy(HttpRequestCacheLevel.NoCacheNoStore);
                //req.AllowAutoRedirect = false;
                WebHeaderCollection col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                col.Add("Upgrade-Insecure-Requests", "1");
                req.Host = "trade.sbifxt.co.jp";
                req.Referer = "https://trade.sbifxt.co.jp/aweb/home.jsp";
                req.CookieContainer = cookies;
                int money = 0;
                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                {
                    log.Debug("res:" + res.StatusDescription);
                    Debug.WriteLine("res:" + res.StatusDescription);

                    /*using (Stream sr = res.GetResponseStream())
                    {
                        Stream s2 = sr;
                        if (res.ContentEncoding.ToLower().Contains("gzip"))
                            s2 = new GZipStream(sr, CompressionMode.Decompress);
                        else if (res.ContentEncoding.ToLower().Contains("deflate"))
                            s2 = new DeflateStream(sr, CompressionMode.Decompress);
                        HtmlAgilityPack.HtmlDocument doc = new HtmlAgilityPack.HtmlDocument();
                        doc.Load(s2, true);
                        try
                        {
                            HtmlAgilityPack.HtmlNode node = doc.DocumentNode.SelectSingleNode("//td[@class='wdRequest_payPossibleAmount']");
                            money = int.Parse(node.InnerText.Trim().Replace("円", ""));
                        }
                        catch (Exception e) { }

                    } */
                }
                Thread.Sleep(500);
                req = (HttpWebRequest)WebRequest.Create("https://trade.sbifxt.co.jp/api_fxt/HttpApi/RefDeposit.aspx");
                req.Method = "POST";

                string param = "";
                var dic = new Dictionary<string, string>();
                dic["SESN"] = sesn;
                dic["GUID"] = "RefDeposit_" + Main.getGuid();

                foreach (string key in dic.Keys)
                    param += String.Format("{0}={1}&", key, dic[key]);
                byte[] data = Encoding.ASCII.GetBytes(param);

                req.ContentType = "application/x-www-form-urlencoded";
                req.Accept = "text/plain, */*; q=0.01";
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                //req.AllowAutoRedirect = false;
                req.KeepAlive = true;
                req.CachePolicy = new HttpRequestCachePolicy(HttpRequestCacheLevel.NoCacheNoStore);
                col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                col.Add("X-Requested-With", "XMLHttpRequest");
                col.Add("Origin", "https://trade.sbifxt.co.jp");
                req.Host = "trade.sbifxt.co.jp";
                req.Referer = "https://trade.sbifxt.co.jp/aweb/wd.jsp?tab=WdRequest";
                req.CookieContainer = cookies;
                req.ContentLength = data.Length;

                using (Stream reqStream = req.GetRequestStream())
                    reqStream.Write(data, 0, data.Length);

                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                {
                    log.Debug("res:" + res.StatusDescription);
                    Debug.WriteLine("res:" + res.StatusDescription);
                    using (Stream sr = res.GetResponseStream())
                    {
                        Stream s2 = sr;
                        if (res.ContentEncoding.ToLower().Contains("gzip"))
                            s2 = new GZipStream(sr, CompressionMode.Decompress);
                        else if (res.ContentEncoding.ToLower().Contains("deflate"))
                            s2 = new DeflateStream(sr, CompressionMode.Decompress);
                        using (var reader = new StreamReader(s2, Encoding.GetEncoding("UTF-8")))
                        {
                            string line = reader.ReadToEnd();
                            string[] items = line.Split('\t');
                            int status = int.Parse(items[1]);
                            if (status == OrderResult.STAUS_OK)
                            {
                                money = (int)decimal.Parse(items[6]);
                            }
                            else
                            {
                                Host.AddErrorHistory("出金可能額を取得できませんでした");
                                return;

                            }
                        }
                    }

                }
                bool bpay = false;
                if (money > 0)
                {

                    int count=0;
                    while (count < 2)
                    {
                        //ssoLogin
                        req = (HttpWebRequest)WebRequest.Create("https://trade.sbifxt.co.jp/api_fxt/HttpApi/RequestWd.aspx");
                        req.Method = "POST";

                        param = "";
                        dic = new Dictionary<string, string>();
                        dic["EXECUTE"] = count.ToString(); 
                        dic["AMOUNT"] = money.ToString();
                        dic["SESN"] = sesn;
                        dic["GUID"] = "RequestWd_" + Main.getGuid();

                        foreach (string key in dic.Keys)
                            param += String.Format("{0}={1}&", key, dic[key]);
                        data = Encoding.ASCII.GetBytes(param);

                        req.ContentType = "application/x-www-form-urlencoded";
                        req.Accept = "text/plain, */*; q=0.01";
                        req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                        //req.AllowAutoRedirect = false;
                        req.KeepAlive = true;
                        req.CachePolicy = new HttpRequestCachePolicy(HttpRequestCacheLevel.NoCacheNoStore);
                        col = req.Headers;
                        col.Add("Accept-Encoding", "gzip, deflate, br");
                        col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                        col.Add("X-Requested-With", "XMLHttpRequest");
                        col.Add("Origin", "https://trade.sbifxt.co.jp");
                        req.Host = "trade.sbifxt.co.jp";
                        req.Referer = "https://trade.sbifxt.co.jp/aweb/wd.jsp?tab=WdRequest";
                        req.CookieContainer = cookies;
                        req.ContentLength = data.Length;

                        using (Stream reqStream = req.GetRequestStream())
                            reqStream.Write(data, 0, data.Length);

                        using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                        {
                            log.Debug("res:" + res.StatusDescription);
                            Debug.WriteLine("res:" + res.StatusDescription);

                            using (Stream sr = res.GetResponseStream())
                            {
                                Stream s2 = sr;
                                if (res.ContentEncoding.ToLower().Contains("gzip"))
                                    s2 = new GZipStream(sr, CompressionMode.Decompress);
                                else if (res.ContentEncoding.ToLower().Contains("deflate"))
                                    s2 = new DeflateStream(sr, CompressionMode.Decompress);
                                using (var reader = new StreamReader(s2, Encoding.GetEncoding("UTF-8")))
                                {
                                    string line = reader.ReadToEnd();
                                    string[] items = line.Split('\t');
                                    int status = int.Parse(items[1]);
                                    if (status == OrderResult.STAUS_OK)
                                    {
                                        bpay = true;
                                    }
                                }
                            }
                        }
                        if (bpay)
                        {
                            if (count == 0)
                            {
                                Thread.Sleep(5 * 1000);
                            }
                        }
                        else
                        {
                            break;
                        }
                        count++;
                    }
                    if (bpay)
                    {
                        bpay = false;
                        req = (HttpWebRequest)WebRequest.Create("https://trade.sbifxt.co.jp/api_fxt/HttpApi/RefWdRequest.aspx");
                        req.Method = "POST";

                        param = "";
                        dic = new Dictionary<string, string>();
                        dic["SESN"] = sesn;
                        dic["GUID"] = "RefWdRequest_" + Main.getGuid();

                        foreach (string key in dic.Keys)
                            param += String.Format("{0}={1}&", key, dic[key]);
                       data = Encoding.ASCII.GetBytes(param);

                        req.ContentType = "application/x-www-form-urlencoded";
                        req.Accept = "text/plain, */*; q=0.01";
                        req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                        //req.AllowAutoRedirect = false;
                        req.KeepAlive = true;
                        req.CachePolicy = new HttpRequestCachePolicy(HttpRequestCacheLevel.NoCacheNoStore);
                        col = req.Headers;
                        col.Add("Accept-Encoding", "gzip, deflate, br");
                        col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                        col.Add("X-Requested-With", "XMLHttpRequest");
                        col.Add("Origin", "https://trade.sbifxt.co.jp");
                        req.Host = "trade.sbifxt.co.jp";
                        req.Referer = "https://trade.sbifxt.co.jp/aweb/wd.jsp?tab=WdRequest";
                        req.CookieContainer = cookies;
                        req.ContentLength = data.Length;

                        using (Stream reqStream = req.GetRequestStream())
                            reqStream.Write(data, 0, data.Length);

                        using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                        {
                            log.Debug("res:" + res.StatusDescription);
                            Debug.WriteLine("res:" + res.StatusDescription);

                            using (Stream sr = res.GetResponseStream())
                            {
                                Stream s2 = sr;
                                if (res.ContentEncoding.ToLower().Contains("gzip"))
                                    s2 = new GZipStream(sr, CompressionMode.Decompress);
                                else if (res.ContentEncoding.ToLower().Contains("deflate"))
                                    s2 = new DeflateStream(sr, CompressionMode.Decompress);
                                using (var reader = new StreamReader(s2, Encoding.GetEncoding("UTF-8")))
                                {
                                    string line = reader.ReadToEnd();
                                    string[] items = line.Split('\t');
                                    int status = int.Parse(items[1]);
                                    if (status == OrderResult.STAUS_OK)
                                    {
                                        bpay = true;
                                    }
                                }
                            }
                        }
                    }
                }
                Task.Run(() =>
                {
                    Thread.Sleep(3000);
                    if (bpay)
                    {
                        Host.AddInfoHistory("出金依頼を完了しました。(金額:" + money + "円)");
                    }
                    else
                    {
                        Host.AddErrorHistory("出金依頼に失敗しました。");
                    }
                });

            }
            catch (Exception e)
            {
                log.Error("Log on error:" + e.Message);
                Host.AddErrorHistory($"出金操作に失敗しました。({e.Message})");

            }
            log.Debug("End");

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
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create("https://www.sbifxt.co.jp/login.html");
                req.Method = "GET";
                req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                WebHeaderCollection col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                col.Add("Upgrade-Insecure-Requests", "1");
                req.Host = "www.sbifxt.co.jp";
                req.Referer = "https://www.sbifxt.co.jp/";
                req.CookieContainer = cookies;
                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                {
                    log.Debug("res:" + res.StatusDescription);
                }

                //login 
                req = (HttpWebRequest)WebRequest.Create("https://trade.sbifxt.co.jp/aweb/Login");
                req.Method = "POST";

                string param = "";
                var dic = new Dictionary<string, string>();
                dic["ID"] = id;
                dic["PASS"] = pass;
                dic["GUID"] = "12345";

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
                col.Add("Origin", "https://www.sbifxt.co.jp");
                req.Host = "trade.sbifxt.co.jp";
                req.Referer = "https://www.sbifxt.co.jp/login.html";
                req.CookieContainer = cookies;
                req.ContentLength = data.Length;

                using (Stream reqStream = req.GetRequestStream())
                    reqStream.Write(data, 0, data.Length);

                int concent = -1;
                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                {
                    string text = "";
                    using (Stream sr = res.GetResponseStream())
                    {
                        Stream s2 = sr;
                        if (res.ContentEncoding.ToLower().Contains("gzip"))
                            s2 = new GZipStream(sr, CompressionMode.Decompress);
                        else if (res.ContentEncoding.ToLower().Contains("deflate"))
                            s2 = new DeflateStream(sr, CompressionMode.Decompress);
                        using (var reader = new StreamReader(s2, Encoding.GetEncoding("UTF-8")))
                        {
                            text += reader.ReadToEnd();
                            int p = text.IndexOf("SESN");
                            if (p >= 0)
                            {
                                try
                                {
                                    string s = text.Substring(p);
                                    p = s.IndexOf(",");
                                    s = s.Substring(p+1);
                                    int sp = s.IndexOf("\"")+1;
                                    int ep = s.Substring(sp).IndexOf("\"")+sp;
                                    sesn = s.Substring(sp, ep - sp);
                                    logined = true;
                                    log.Debug("Found SESN:" + sesn);
                                }
                                catch 
                                {

                                }

                            }
                            else
                            {
                                concent = text.IndexOf("承諾");
                            }
                        }


                    }
                }

                if (concent >= 0)
                {
                    return "何かの承諾を求められています。WEBページにアクセスして承諾してください";
                }

                //Home
                req = (HttpWebRequest)WebRequest.Create("https://trade.sbifxt.co.jp/aweb/home.jsp");
                req.Method = "GET";
                req.ContentType = "application/x-www-form-urlencoded";
                req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                col.Add("Upgrade-Insecure-Requests", "1");
                req.Host = "trade.sbifxt.co.jp";
                req.Referer = "https://trade.sbifxt.co.jp/aweb/Login";
                req.CookieContainer = cookies;
                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                {
                    string text = "";
                    using (Stream sr = res.GetResponseStream())
                    {
                        Stream s2 = sr;
                        if (res.ContentEncoding.ToLower().Contains("gzip"))
                            s2 = new GZipStream(sr, CompressionMode.Decompress);
                        else if (res.ContentEncoding.ToLower().Contains("deflate"))
                            s2 = new DeflateStream(sr, CompressionMode.Decompress);
                        using (var reader = new StreamReader(s2, Encoding.GetEncoding("UTF-8")))
                            text += reader.ReadToEnd();
                        /*using (var reader = new StreamReader(res.GetResponseStream(), Encoding.GetEncoding("UTF-8")))
                          {
                              //HtmlAgilityPack.HtmlDocument doc = new HtmlAgilityPack.HtmlDocument();
                             // doc.Load(reader);

                             // string source = doc.DocumentNode.SelectSingleNode("//script[contains(text(), 'SESN')]").InnerHtml;
                              //Match m = Regex.Match(source, ".*SESN\\\", value: \\\"([0-9A-Z-]*)\\\"");
                              try
                              {
                                  sesn = m.Groups[1].Value;//Match m = r[1];
                              }
                              catch (Exception e)
                              {
                                  log.Error("Result rate Error:" + e.Message);
                                  Debug.WriteLine("Result rate Error:" + e.Message);
                              }
                              //sesn = doc.DocumentNode..SelectSingleNode("//input[@name='SESN']").Attributes["value"].Value;
                              logined = true;
                              log.Debug("Found SESN:" + sesn);
                          }*/



                    }


                }
            }
            catch (Exception e)
            {
                log.Error("LOg off error:" + e.Message);
                return e.Message;
            }
            log.Debug("End");
            if (logined)
            {
                //heartbeatTimer = new System.Threading.Timer(heartbeatProc, null, 0, 500);

            }
            return (logined) ? null : "MISS";



        }
        [MethodImpl(MethodImplOptions.Synchronized)]
        private void heartbeatProc(object obj)
        {
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create((_demo) ? "https://fx.rakuten-sec.co.jp/api/APIGetASSpeedData?tkt=1" : "https://fx.rakuten-sec.co.jp/api/APIGetASSpeedData?tkt=1");
                req.Method = "GET";

                req.ContentType = "application/x-www-form-urlencoded"; 
                 req.Accept = "text/plain,*/*;q=0.8";
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                WebHeaderCollection col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                col.Add("Upgrade-Insecure-Requests", "1");
                req.Host = "fx.rakuten-sec.co.jp" ;
                req.Referer = (_demo) ? "https://fx.rakuten-sec.co.jp/web/PIATT/RunSpeed0.html?1.2" : "https://fx.rakuten-sec.co.jp/web/PIATT/RunSpeed0.html?1.2";
                req.CookieContainer = cookies;

                /*CookieCollection c = req.CookieContainer.GetCookies(new Uri("https://fx.rakuten-sec.co.jp"));
                foreach(System.Net.Cookie ck in c)
                {
                    Debug.WriteLine(ck.Name + "=" + ck.Value);
                }
                CookieCollection c2 = req.CookieContainer.GetCookies(new Uri("https://fx.rakuten-sec.co.jp/web/"));
                foreach (System.Net.Cookie ck in c2)
                {
                    Debug.WriteLine(ck.Name + "==" + ck.Value);
                } */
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
                log.Error("Log off error:" + e.Message);

            }
        }

        private bool logoff()
        {
            log.Debug("Start");
            if (cookies != null)
            {

                try
                {
                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create("https://trade.sbifxt.co.jp/api_fxt/HttpApi/Logout.aspx");
                    req.Method = "PUT";

                    string param = "";
                    var dic = new Dictionary<string, string>();
                    dic["SESN"] = sesn;
                    dic["GUID"] = "Logout_"+Main.getGuid();

                    foreach (string key in dic.Keys)
                        param += String.Format("{0}={1}&", key, dic[key]);

                    byte[] data = Encoding.ASCII.GetBytes(param);

                    req.ContentType = "application/x-www-form-urlencoded";
                    req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
                    req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                    WebHeaderCollection col = req.Headers;
                    col.Add("Accept-Encoding", "gzip, deflate, br");
                    col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                    col.Add("Origin", "https://www.sbifxt.co.jp");
                    req.Host = "trade.sbifxt.co.jp";
                    req.Referer = "https://trade.sbifxt.co.jp/aweb/logout.jsp";
                    req.CookieContainer = cookies;
                    req.ContentLength = data.Length;

                    using (Stream reqStream = req.GetRequestStream())
                        reqStream.Write(data, 0, data.Length);

                    using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                    {
                        log.Error("Log offed");
                    }
                }
                catch (Exception e)
                {
                    log.Error("Log off error:" + e.Message);
                    return false;
                }
                cookies = null;
            }

            return true;
        }
        protected ErrorInfo ConvertToErrorInfo(string message)
        {
            log.Info("ConvertToError:" + message);
            ErrorInfo info = new ErrorInfo();
            int code = OrderResult.ERROR_OTHER;
            foreach (KeyValuePair<string, int> kv in _errorToCode)
            {
                if (message.IndexOf(kv.Key) >= 0)
                {
                    code = kv.Value;
                    break;
                }
            }
            info.Code = code;
            info.Message = message;
            return info;
        }
        public static string getGuid()
        {
            string guid = Guid.NewGuid().ToString();
            guid = guid.Replace("{", "");
            guid = guid.Replace("}", "");
            return guid;
        }
    }
}
