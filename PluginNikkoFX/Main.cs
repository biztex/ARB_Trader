using HtmlAgilityPack;
using Microsoft.Win32;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using PluginBase;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Cache;
using System.Runtime.CompilerServices;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web;

namespace PluginNikkoFX
{
    public class Main : PluginBase.CBase, PluginBase.IClient
    {
        log4net.ILog log = log4net.LogManager.GetLogger(System.Reflection.MethodBase.GetCurrentMethod().DeclaringType);

        public static Dictionary<int, string> _idToSymbol = new Dictionary<int, string>();
        public static Dictionary<string, int> _symbolToId = new Dictionary<string, int>();


        public const int OPEN = 0;
        public const int CLOSE = 1;

        public string latest_symbol;
        public decimal latest_rate=0;
        public bool latest_busy = false;

#pragma warning disable CS0169 // フィールド 'Main.orderNo' は使用されていません
        private string orderNo;
#pragma warning restore CS0169 // フィールド 'Main.orderNo' は使用されていません
        private System.Random rand;


        private int _wid;
        public string _rtuid;
        public string _agent = "Mozilla/5.0 (Windows NT 10.0; WOW64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/90.0.4430.212 Safari/537.36";
#pragma warning disable CS0108 // 'Main._userid' は継承されたメンバー 'CBase._userid' を非表示にします。非表示にする場合は、キーワード new を使用してください。
        private string _userid = null;
#pragma warning restore CS0108 // 'Main._userid' は継承されたメンバー 'CBase._userid' を非表示にします。非表示にする場合は、キーワード new を使用してください。
        private ManualResetEvent _orevent = new ManualResetEvent(false);
        public OrderResult _result;
        private System.Threading.Timer heartbeatTimer;

        public Dictionary<string, int> _errorToCode = new Dictionary<string, int>()
        {
                    {"再ログイン",  OrderResult.ERROR_LOGOUTRED},
                    {"約定しません",  OrderResult.ERROR_SLIPPED},
                    {"証拠金が不足",  OrderResult.ERROR_SHORTAGE},
                    {"建玉がありません",  OrderResult.ERROR_NOPOSISION},
                    {"停止",  OrderResult.ERROR_CONCURRENT},
                    {"規制",  OrderResult.ERROR_REJECTED}
        };

        private Quote quote = null;


        public Main()
         {
            if (_idToSymbol.Count == 0)
            {

                _idToSymbol.Add(2001, "USDJPY");
                _idToSymbol.Add(2002, "EURJPY");
                _idToSymbol.Add(2010, "EURUSD");
                _idToSymbol.Add(2003, "GBPJPY");
                _idToSymbol.Add(2011, "GBPUSD");
                _idToSymbol.Add(2006, "CADJPY");
                _idToSymbol.Add(2004, "AUDJPY");
                _idToSymbol.Add(2012, "AUDUSD");
                _idToSymbol.Add(2007, "NZDJPY");
                _idToSymbol.Add(2005, "CHFJPY");
                _idToSymbol.Add(2008, "ZARJPY");
            }
            if (_symbolToId.Count == 0)
            {
                foreach (KeyValuePair<int, string> kv in _idToSymbol)
                {
                    _symbolToId.Add(kv.Value, kv.Key);
                }
            }
            rand = new System.Random(1000);
            ConcurrentTime = 10000;
            RejectedWaitTime = 1000;


        }

        override
        public string Name
        {
            get
            {
                return "日興証券FX";
            }
        }

        public string Prefix {
            get
            {
                return "NikkoFX";
            }
        }
        override
        public int SlipDigit
        {
            get
            {
                return 1;
            }
        }
        /*override
         public int HasOption
         {
             get
             {
                 return OPTION_DEMO;
             }
         } */
        override
        public int QuoterId
        {
            get
            {
                return Brokers.NeomobaFX | Brokers.OTHER;
            }
        }

        public bool Tradable { get { return false; } }

        override
        protected string Start(List<string> symbols, string id, string password, bool dm, bool closeall, bool dmy)
        {
            
            log.Info("Start");
            _demo = dm;
            _dummy = dmy;
            _closeall = closeall;
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls12;
            string[] items = password.Split('|');
            if (items.Count() < 3)
            {
                Host.SetError(Name + "パスワードもしくは支店コードまたは取引ﾊﾟｽﾜｰﾄﾞが設定されていません。");
                log.Error("pass:" + password);
                return "NC";
            }

            string res = login(id, items[0], items[1], items[2]);
            if (res!= null)
            {
                Host.SetError( Name + $"のログインに失敗しました。({res})");
                log.Error("Login Failed:" + id + "-" + password);
                return res;    
            }
            quote = new Quote(Host,  this, ID,cookies, _userid, _idToSymbol, ref _orevent);
            //quote.StartStream(cookies);
            Host.AddInfoHistory(Name + "にログインしました。");
            //Thread.Sleep(500);
            heartbeatTimer = new System.Threading.Timer(heartbeatProc, null, 10 * 15 * 1000, 10 * 15 * 1000);
            log.Debug("End");
            return null;
        }
        override
        public void Stop()
        {
            log.Info("Start");

            if (heartbeatTimer != null)
            {
                heartbeatTimer.Dispose();
                heartbeatTimer = null;

            }
            if (quote != null){
                quote.logout();
                quote.Stop();
            }
            quote =null;
            logout();
            Debug.WriteLine("Stoped");
        }
 #if !DEMO
       [MethodImpl(MethodImplOptions.Synchronized)]
        public OrderResult QueryNewOrder(string symbol, int lots, int side, int type, int cross, decimal rate, decimal slip, string extra)
        {
            //DateTime intime = DateTime.Now;
            if (_dummy)
            {
                OrderResult rslt = new OrderResult();
                Thread.Sleep(_rand.Next(100, 300));
                rslt.Status = OrderResult.STAUS_OK;
                rslt.Contracts = new List<ContractInfo>();
                ContractInfo info = new ContractInfo();
                info.Rate = rate;
                info.Lots = lots;
                rslt.Contracts.Add(info);
                return rslt;
            }
            JObject json0 = new JObject();
            json0.Add("orderId", null);
            json0.Add("openCloseType", 1);
            json0.Add("straddle", 5);
            json0.Add("orderMethod", 2);
            json0.Add("orderType", 2);
            json0.Add("symbolCode", _symbolToId[symbol].ToString());
            json0.Add("buySellType", (side == BUY) ? 1 : 2);
#if DEBUG
            json0.Add("orderAmount", lots);
#else
            json0.Add("orderAmount", lots*100);
#endif
            json0.Add("orderPrice", rate.ToString());
            json0.Add("slippagePrice", slip);
            json0.Add("adjPrice", null);
            json0.Add("expireDateType", 7);//FIFO
            json0.Add("expireDate", null);
            json0.Add("orderStatus", null);

            JArray oa = new JArray();
            oa.Add(json0);

            JObject json = new JObject();
            json.Add("orderId", null);
            json.Add("orderClass", 2);
            json.Add("correctableFlag", null);
            json.Add("cancelableFlag", null);
            json.Add("cancelOtherOrder", null);
            json.Add("positionId", null);
            json.Add("orderDetail", oa);


            JToken result = null;
            _result = null;
            quote._responed = false;
 
            using (HttpWebResponse res = Order2("https://nikkofxgweb.smbcnikko.co.jp/griffin-frontap-pc/neworder", json))
            {

                try
                {
                    using (Stream resStream = res.GetResponseStream())
                    using (var reader = new StreamReader(resStream, Encoding.GetEncoding("utf-8")))
                    {
                        string text = reader.ReadToEnd();
                        if (text[0] == '[')
                        {
                            result = JArray.Parse(text).First();// reader.ReadToEnd());
                        }
                        else
                        {
                            result = JObject.Parse(text);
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
            or.Status = OrderResult.STAUS_ERROR;

            try
            {
                if (result != null)
                {
                   // JArray ra = result;
                    JToken key = result.SelectToken("message");
                    if (key == null)
                    {
                        if (_result == null)
                        {
                            int count = 0;
                            while (count++ < 2)
                            {
                                _orevent.Reset();
                                _orevent.WaitOne(10000);
                                if (quote._responed)
                                {
                                    break;
                                }
                            }
                        }
                        if (_result == null)
                        {
                            log.Error("Result None");
                            Debug.WriteLine("Result None");
                            or.Error = new List<ErrorInfo>();
                            or.Error.Add(ConvertToErrorInfo("9999 結果を取得できませんでした。"));

                        }
                        else if (_result.Status == OrderResult.STAUS_OK)
                        {
                            or.Date = _result.Date;
                            or.Contracts = _result.Contracts;
                            or.Status = OrderResult.STAUS_OK;

                        }
                        else
                        {
                            or.Date = _result.Date;
                            or.Error = _result.Error;

                        }
                    }
                    else
                    {
                        or.Error = new List<ErrorInfo>();
                        JToken t = result.SelectToken("message");
                        if (t != null)
                        {

                            or.Error.Add(ConvertToErrorInfo(t.ToString()));
                        }
                        else
                        {
                            or.Error.Add(ConvertToErrorInfo(OrderResult.ERROR_OTHER, $"応答の分析に失敗しました。({result})"));
                        }

                    }
                }
                else
                {
                    log.Error("Result miss");
                    Debug.WriteLine("Result Miss");
                    or.Error = new List<ErrorInfo>();
                    or.Error.Add(ConvertToErrorInfo(OrderResult.ERROR_OVERTIME, "応答がありませんでした。"));

                }
            }
            catch (Exception e)
            {
                log.Error("Result Serialize Error:" + e.Message);
                Debug.WriteLine("Result Serialize Error:" + e.Message);
                or.Error = new List<ErrorInfo>();
                or.Error.Add(ConvertToErrorInfo(OrderResult.ERROR_OTHER, "応答の分析に失敗しました。"));
                if (result != null)
                {
                    log.Error("Result:" + result.ToString());
                }
            }
            quote.GetOrderList(0);
            log.Debug("End");
            return or;
        }

        [MethodImpl(MethodImplOptions.Synchronized)]
        public OrderResult QueryCancelLimitOrder(string ordernum)
        {

            return null;

        }

        [MethodImpl(MethodImplOptions.Synchronized)]
        public OrderResult QueryAllCloseOrder(string symbol, int lots, int side,  decimal bidrate, decimal askrate, decimal slip, string extra)
        {
           // DateTime intime = DateTime.Now;
            decimal rate = (side == BUY)  ? bidrate : askrate;
#pragma warning disable CS0219 // 変数 'param' は割り当てられていますが、その値は使用されていません
            string param = "";
#pragma warning restore CS0219 // 変数 'param' は割り当てられていますが、その値は使用されていません
            decimal bid = (side == BUY) ? quote.GetBidAsk(symbol, side) : rate;
            decimal ask = (side == SELL) ? quote.GetBidAsk(symbol, side) : rate;
            if (_dummy)
            {
                OrderResult _result = new OrderResult();
                Thread.Sleep(_rand.Next(100, 300));
                _result.Status = OrderResult.STAUS_OK;
                _result.Contracts = new List<ContractInfo>();
                ContractInfo info = new ContractInfo();
                info.Rate = (side == BUY) ? bid : ask;
                info.Lots = lots;
                _result.Contracts.Add(info);
                return _result;
            }
            if (_closeall)
            {
                slip = 99;
            }
            JObject json0 = new JObject();
            json0.Add("orderId", null);
            json0.Add("openCloseType", 2);
            json0.Add("straddle", 5);
            json0.Add("orderMethod", 2);
            json0.Add("orderType", 2);
            json0.Add("symbolCode", _symbolToId[symbol].ToString());
            json0.Add("buySellType", (side == BUY) ? 2 : 1);
#if DEBUG
            json0.Add("orderAmount", lots);
#else
            json0.Add("orderAmount", lots*100);
#endif
            json0.Add("orderPrice", rate.ToString());
            json0.Add("slippagePrice", slip);
            json0.Add("adjPrice", null);
            json0.Add("expireDateType", 7);//FIFO
            json0.Add("expireDate", null);
            json0.Add("orderStatus", null);

            JArray oa = new JArray();
            oa.Add(json0);

            JObject json = new JObject();
            json.Add("orderId", null);
            json.Add("orderClass", 2);
            json.Add("correctableFlag", null);
            json.Add("cancelableFlag", null);
            json.Add("cancelOtherOrder", null);
            json.Add("positionId", null);
            json.Add("orderDetail", oa);


            JToken result = null;
            _result = null;
            quote._responed = false;
            using (HttpWebResponse res = Order2("https://nikkofxgweb.smbcnikko.co.jp/griffin-frontap-pc/neworder", json))
            {

                try
                {
                    using (Stream resStream = res.GetResponseStream())
                    using (var reader = new StreamReader(resStream, Encoding.GetEncoding("utf-8")))
                    {
                        string text = reader.ReadToEnd();
                        if (text[0] == '[')
                        {
                            result = JArray.Parse(text).First();// reader.ReadToEnd());
                        }
                        else
                        {
                            result = JObject.Parse(text);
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
            or.Status = OrderResult.STAUS_ERROR;

            try
            {
                if (result != null)
                {
                    // JArray ra = result;
                    JToken key = result.SelectToken("message");
                    if (key == null)
                    {
                        if (_result == null)
                        {
                            int count = 0;
                            while (count++ < 2)
                            {
                                _orevent.Reset();
                                _orevent.WaitOne(10000);
                                if (quote._responed)
                                {
                                    break;
                                }
                            }
                        }
                        if (_result == null)
                        {
                            log.Error("Result None");
                            Debug.WriteLine("Result None");
                            or.Error = new List<ErrorInfo>();
                            or.Error.Add(ConvertToErrorInfo("9999 結果を取得できませんでした。"));

                        }
                        else if (_result.Status == OrderResult.STAUS_OK)
                        {
                            or.Date = _result.Date;
                            or.Contracts = _result.Contracts;
                            or.Status = OrderResult.STAUS_OK;

                        }
                        else
                        {
                            or.Date = _result.Date;
                            or.Error = _result.Error;

                        }
                    }
                    else
                    {
                        or.Error = new List<ErrorInfo>();
                        JToken t = result.SelectToken("message");
                        if (t != null)
                        {

                            or.Error.Add(ConvertToErrorInfo(t.ToString()));
                        }
                        else
                        {
                            or.Error.Add(ConvertToErrorInfo(OrderResult.ERROR_OTHER, $"応答の分析に失敗しました。({result})"));
                        }

                    }
                }
                else
                {
                    log.Error("Result miss");
                    Debug.WriteLine("Result Miss");
                    or.Error = new List<ErrorInfo>();
                    or.Error.Add(ConvertToErrorInfo(OrderResult.ERROR_OVERTIME, "応答がありませんでした。"));

                }
            }
            catch (Exception e)
            {
                log.Error("Result Serialize Error:" + e.Message);
                Debug.WriteLine("Result Serialize Error:" + e.Message);
                or.Error = new List<ErrorInfo>();
                or.Error.Add(ConvertToErrorInfo(OrderResult.ERROR_OTHER, "応答の分析に失敗しました。"));
                if (result != null)
                {
                    log.Error("Result:" + result.ToString());
                }
            }
            quote.GetOrderList(0);
            log.Debug("End");
            return or;
        }


        public HttpWebResponse Order2(string url, JObject json)
        {
            HttpWebResponse res = null; 
            Stream reqStream;
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);

                req.Method = "POST";

                byte[] data = Encoding.UTF8.GetBytes(JsonConvert.SerializeObject(json, Formatting.None));
                string ss = Encoding.UTF8.GetString(data);
                req.ContentType = "application/json";
                req.Accept = "application/json, text/javascript, */*; q=0.01";
                req.UserAgent = _agent;// "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                req.AllowAutoRedirect = false;
                WebHeaderCollection col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                //col.Add("Cache-Control", "max-age=0");
                col.Add("X-Requested-With", "XMLHttpRequest");
                col.Add("Origin", "https://nikkofxgweb.smbcnikko.co.jp");
                req.Host = "nikkofxgweb.smbcnikko.co.jp";
                req.Referer = "https://nikkofxgweb.smbcnikko.co.jp/griffin-frontap-pc/main";
                req.KeepAlive = true;
                req.CookieContainer = cookies;
                req.ContentLength = data.Length;


                using (reqStream = req.GetRequestStream())
                {
                    reqStream.Write(data, 0, data.Length);
                }

                res = (HttpWebResponse)req.GetResponse();

            }
            catch (WebException webEx)
            {
                switch (webEx.Status)
                {
                    case WebExceptionStatus.ConnectFailure:
                        log.Error($"Unable to contact the server: {webEx.Status}");
                        break;
                    case WebExceptionStatus.NameResolutionFailure:
                        log.Error($"Unable to resolve address: {webEx.Status}");
                        break;
                    case WebExceptionStatus.ProtocolError:
                        var resp = webEx.Response as HttpWebResponse;
                        if (resp != null)
                        {
                            return resp;
                        }
                        else
                            log.Error($"Error getting handshake from Socket.IO host instance: {webEx.Status}");
                        break;
                    default:
                        log.Error($"Handshake threw an exception... {webEx.Message}");
                        break;
                }
            }
            catch (Exception e)
            {
                log.Error(e.Message);
            }
            log.Debug("End");
            return res;
        }
#endif
            private OrderResultConstruct GetResult()
        {
            OrderResultConstruct result = new OrderResultConstruct();
#pragma warning disable CS0219 // 変数 'miss' は割り当てられていますが、その値は使用されていません
            int miss = 0;
#pragma warning restore CS0219 // 変数 'miss' は割り当てられていますが、その値は使用されていません
            bool success = false;
            //while (miss++ < 0)
            {
                string text = "";
                try
                {
                    string date = DateTime.Now.ToString("yyyy/MM/dd");

                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create($"https://nikkofxgweb.smbcnikko.co.jp/griffin-frontap-pc/allorders?ps=1&pl=1&sl=1&ol=1&ai=1&_={CBase.GetCurrentMilli()}");
                    req.Method = "GET";

                    WebHeaderCollection col = req.Headers;
                    col.Add("Accept-Encoding", "gzip, deflate, br");
                    col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                    col.Add("X-Requested-With", "XMLHttpRequest");

                    req.KeepAlive = true;
                    req.Host = "nikkofxgweb.smbcnikko.co.jp";
                    req.Referer = "https://nikkofxgweb.smbcnikko.co.jp/griffin-frontap-pc/main";

                    req.Accept = "application/json, text/javascript, */*; q=0.01";
                    req.UserAgent = _agent;
                    req.CookieContainer = cookies;

     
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
                                text = reader.ReadToEnd();
                                Console.WriteLine(text);
                                JObject opts = JObject.Parse(text);
                                /*JToken token = opts.SelectToken("rows");
                                JToken first = token.First();
                                JToken cell = first.SelectToken("cell");
                                List<string> items = JsonConvert.DeserializeObject<List<string>>(first.SelectToken("cell").ToString());
                                //result = new OrderResultConstruct();

                                result.orderno = items[2];
                                result.side = (items[4] == "買") ? BUY : SELL;
                                result.phase = (items[5] == "新規") ? OPEN : CLOSE;
                                result.status = (items[15] == "約定済") ? OrderResult.STAUS_OK : OrderResult.STAUS_ERROR;
                                if (result.status == OrderResult.STAUS_OK)
                                {
                                    result.lots = int.Parse(items[7].Replace(",", "")) / 10000;
                                    result.contractprice = decimal.Parse(items[13]);
                                    result.datetime = items[17];
                                    Console.WriteLine("ok:" + text);
                                    
                                }
                                else
                                {
                                    log.Info("miss:" + text);
                                    Console.WriteLine("miss:" + text);
                                }
                                success = true;
                                break;*/



                            }
                        }
                    }
                }
                catch (Exception e)
                {
                    log.Error(e.Message+"-"+text);
                    if (text.IndexOf("セッション切断")>=0)
                    {
                        //break;
                    }
                    //result.status=OrderResult.STAUS_ERROR;
                }

                //Thread.Sleep(500);
            }
            if (!success)
            {
                log.Error("GetResult not successed.");
                result = null;
            }
            log.Debug("End");
            return result;
        }

        private string getOrderUrl()
        {
            string url="";
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create("https://fx20.sysfx2.kabu.co.jp/condor-web-kbc-otc/neworder/newOrder.html?newwindow=true");

                req.Method = "GET";
                req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,image/apng,*/*;q=0.8";

                WebHeaderCollection col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                col.Add("Upgrade-Insecure-Requests", "1");

                req.KeepAlive = true;
                req.Host = "fx20.sysfx2.kabu.co.jp";
                req.Referer = "https://fx20.sysfx2.kabu.co.jp/condor-web-kbc-otc/main/main.html";

                req.UserAgent = _agent;// "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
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
                        doc.Load(s2, Encoding.GetEncoding("UTF-8"));
                        string action = doc.DocumentNode.SelectSingleNode("//form[@id='newOrderForm-4']").Attributes["action"].Value;
                        _wid=int.Parse(action.Substring(action.IndexOf("wid")+4));
                        url = "https://fx20.sysfx2.kabu.co.jp" + action;// doc.DocumentNode.SelectSingleNode("//form[@id='newOrderForm-4']").Attributes["action"].Value;
                     }
                }

            }
            catch (Exception e)
            {
                log.Debug("Error:" + e.Message);
                Host.SetErrorAndRestart("接続に問題が発生したため再接続します", 30);
            }
            return url;
        }

        private string login(string id, string pass, string storeid, string tpass)
        {
            log.Debug("Start");
            cookies = new CookieContainer();
            _userid=null;
            try
            { bool creatertuid = false;
                RegistryKey regkey = Registry.CurrentUser.OpenSubKey(@"Software\ARB\settings", true);
                if (regkey == null )
                {
                    regkey = Registry.CurrentUser.CreateSubKey(@"Software\ARB\settings");
                }
                _rtuid = (string)regkey.GetValue("nikkofx_rtuid", "");

                if (string.IsNullOrEmpty(_rtuid) || rand.Next(0, 1000) > 990)
                {
                    _rtuid = Guid.NewGuid().ToString().ToLower();
                    regkey.SetValue("nikkofx_rtuid", _rtuid);
                    creatertuid = true;
                }
                if (creatertuid)
                {
                    cookies.Add(new Uri("https://smbcnikko.co.jp"), new Cookie("_rt.uid", _rtuid));
                }

                int count = 2;
                while (count-- > 0)
                {
                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create("https://trade.smbcnikko.co.jp/Etc/1/webtoppage/");

                    req.Method = "GET";

                    WebHeaderCollection col = req.Headers;
                    col.Add("Accept-Encoding", "gzip, deflate, br");
                    col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                    col.Add("Upgrade-Insecure-Requests", "1");

                    req.KeepAlive = true;
                    req.Host = "trade.smbcnikko.co.jp";

                    req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/avif,image/webp,image/apng,*/*;q=0.8,application/signed-exchange;v=b3;q=0.9";
                    req.UserAgent = _agent;// "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                    req.CookieContainer = cookies;

                    using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                    {
                        log.Debug("res:" + res.StatusDescription);
                        Debug.WriteLine("res:" + res.StatusDescription);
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
                                text = reader.ReadToEnd();
                                CookieCollection cc = cookies.GetCookies(new Uri("https://smbcnikko.co.jp"));
                                /*foreach (System.Net.Cookie cookie in cc)
                                {
                                    if (cookie.Name.IndexOf("rt.uid") >= 0)
                                    {
                                        _rtuid = cookie.Value;
                                        log.Debug("Found rtuid" + cookie.Value);
                                        Console.WriteLine("rtuid=" + _rtuid);
                                        break;
                                    }
                                } */

                            }
                        }
                    }
                    Thread.Sleep(1000);


                    if (!creatertuid)
                    {
                        cookies.Add(new Uri("https://smbcnikko.co.jp"), new Cookie("_rt.uid", _rtuid));
                    }
                    req = (HttpWebRequest)WebRequest.Create("https://trade.smbcnikko.co.jp/Login/0/login/ipan_web/exec");
                    req.Method = "POST";

                    string param = "";
                    var dic = new Dictionary<string, string>();
                    dic["spHyojiMode"] = "0";
                    dic["syokiGamen"] = "0";
                    dic["rtuid"] = _rtuid;
                    dic["ntt"] = "";
                    dic["koza1"] = storeid;
                    dic["koza2"] = id;
                    dic["passwd"] = pass;
                    dic["logIn.x"] = rand.Next(50, 130).ToString();
                    dic["logIn.y"] = rand.Next(10, 30).ToString();

                    foreach (string key in dic.Keys)
                        param += String.Format("{0}={1}&", key, dic[key]);
                    param = param.Substring(0, param.Length - 1);
                    byte[] data = Encoding.ASCII.GetBytes(param);


                    col = req.Headers;
                    col.Add("Accept-Encoding", "gzip, deflate, br");
                    col.Add("Accept-Language", "ja,en-US;q=0.9,en;q=0.8");
                    col.Add("Upgrade-Insecure-Requests", "1");
                    col.Add("Origin", "https://trade.smbcnikko.co.jp");
                    col.Add("Sec-Fetch-Dest", "document");
                    col.Add("Sec-Fetch-Mode", "navigate");
                    col.Add("Sec-Fetch-Site", "same-origin");
                    col.Add("Sec-Fetch-User", "?1");

                    req.Host = "trade.smbcnikko.co.jp";
                    req.KeepAlive = true;
                    //req.AllowAutoRedirect = false;
                    req.Referer = "https://trade.smbcnikko.co.jp/Etc/1/webtoppage/";
                    req.ContentType = "application/x-www-form-urlencoded";
                    req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/avif,image/webp,image/apng,*/*;q=0.8,application/signed-exchange;v=b3;q=0.9";
                    req.UserAgent = _agent;// "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                    req.CookieContainer = cookies;
                    req.ContentLength = data.Length;

                    using (Stream reqStream = req.GetRequestStream())
                        reqStream.Write(data, 0, data.Length);

                    string mainurl = "";
                    using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                    {
                        log.Debug("res:" + res.StatusDescription);
                        string text = "";
                        using (Stream sr = res.GetResponseStream())
                        {
                            Stream s2 = sr;
                            if (res.ContentEncoding.ToLower().Contains("gzip"))
                                s2 = new GZipStream(sr, CompressionMode.Decompress);
                            else if (res.ContentEncoding.ToLower().Contains("deflate"))
                                s2 = new DeflateStream(sr, CompressionMode.Decompress);

                            HtmlAgilityPack.HtmlDocument doc = new HtmlAgilityPack.HtmlDocument();
                            doc.Load(s2);

                            text = doc.DocumentNode.InnerHtml;
                            if (text != "")
                            {
                                if (text.IndexOf("パスワードに誤りがあります") > 0)
                                {
                                    Host.AddErrorHistory("[" + Name + "] 支店コード、口座番号、またはパスワードが違います。");
                                    return null;
                                }
                                else if (text.IndexOf("規定回数") > 0)
                                {
                                    Host.AddErrorHistory("[" + Name + "] パスワードロック中です。認証の失敗が規定回数を超えたためパスワードがロックされました。");
                                    return null;
                                }
                                else if (text.IndexOf("メンテナンスを") > 0)
                                {
                                    Host.AddErrorHistory("[" + Name + "] 只今メンテナンスを行っております。");
                                    return null;
                                }
                            }
                            List<HtmlNode> hrefs = doc.DocumentNode.SelectNodes("//a").ToList<HtmlNode>();
                            foreach (HtmlNode hn in hrefs)
                            {
                                string href = hn.GetAttributeValue("href", "");
                                if (href.IndexOf("torihikiguide") != -1)
                                {
                                    mainurl = href;
                                }
                            }
                        }

                    }


                    if (!string.IsNullOrEmpty(mainurl))
                    {
                        Thread.Sleep(1000);
                        mainurl = "https://trade.smbcnikko.co.jp" + mainurl;

                        req = (HttpWebRequest)WebRequest.Create(mainurl);
                        req.Method = "GET";

                        col = req.Headers;
                        col.Add("Accept-Encoding", "gzip, deflate, br");
                        col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                        col.Add("Upgrade-Insecure-Requests", "1");

                        req.KeepAlive = true;
                        req.Host = "trade.smbcnikko.co.jp";
                        req.Referer = "https://trade.smbcnikko.co.jp/Login/0/login/ipan_web/exec";

                        req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/avif,image/webp,image/apng,*/*;q=0.8,application/signed-exchange;v=b3;q=0.9";
                        req.UserAgent = _agent;// "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                        req.CookieContainer = cookies;

                        string fxurl = null;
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
                                HtmlAgilityPack.HtmlDocument doc = new HtmlAgilityPack.HtmlDocument();
                                doc.Load(s2, Encoding.GetEncoding("UTF-8"));
                                List<HtmlNode> hrefs = doc.DocumentNode.SelectNodes("//a").ToList<HtmlNode>();
                                foreach (HtmlNode hn in hrefs)
                                {
                                    string href = hn.GetAttributeValue("href", "");
                                    if (href.IndexOf("fxraptor/sso") != -1)
                                    {
                                        fxurl = href;
                                        break;
                                    }
                                }
                            }
                        }
                        if (!string.IsNullOrEmpty(fxurl))
                        {
                            Thread.Sleep(1000);
                            Console.WriteLine(fxurl);
                            req = (HttpWebRequest)WebRequest.Create("https://trade.smbcnikko.co.jp" + fxurl);

                            req.Method = "GET";

                            col = req.Headers;
                            col.Add("Accept-Encoding", "gzip, deflate, br");
                            col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                            col.Add("Upgrade-Insecure-Requests", "1");

                            req.KeepAlive = true;
                            req.Host = "trade.smbcnikko.co.jp";
                            req.Referer = mainurl;

                            req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/avif,image/webp,image/apng,*/*;q=0.8,application/signed-exchange;v=b3;q=0.9";
                            req.UserAgent = _agent;// "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                            req.CookieContainer = cookies;

                            string ssourl = null;
                            string tokenId = null;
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
                                    HtmlAgilityPack.HtmlDocument doc = new HtmlAgilityPack.HtmlDocument();
                                    doc.Load(s2, Encoding.GetEncoding("UTF-8"));
                                    ssourl = doc.DocumentNode.SelectSingleNode("//form[@id='frm_chart']").Attributes["action"].Value;
                                    tokenId = doc.DocumentNode.SelectSingleNode("//input[@name='tokenId']").Attributes["value"].Value;
                                }
                            }
                            if (!string.IsNullOrEmpty(ssourl))
                            {
                                //Console.WriteLine(ssourl);
                                Thread.Sleep(5000);
                                req = (HttpWebRequest)WebRequest.Create("https://trade.smbcnikko.co.jp" + ssourl);
                                req.Method = "POST";

                                param = "";
                                dic = new Dictionary<string, string>();
                                dic["tokenId"] = tokenId;
                                dic["toriPasswd"] = tpass;
                                dic["funcId"] = "03";
                                dic["x"] = rand.Next(50, 100).ToString();
                                dic["y"] = rand.Next(10, 30).ToString();

                                foreach (string key in dic.Keys)
                                    param += String.Format("{0}={1}&", key, dic[key]);
                                param = param.Substring(0, param.Length - 1);
                                Console.WriteLine(param);
                                data = Encoding.ASCII.GetBytes(param);


                                col = req.Headers;
                                col.Add("Accept-Encoding", "gzip, deflate, br");
                                col.Add("Accept-Language", "ja,en-US;q=0.9,en;q=0.8");
                                col.Add("Upgrade-Insecure-Requests", "1");
                                col.Add("Cache-Control", "max-age=0");
                                col.Add("Origin", "https://trade.smbcnikko.co.jp");

                                req.Host = "trade.smbcnikko.co.jp";
                                req.KeepAlive = true;
                                req.Referer = "https://trade.smbcnikko.co.jp" + fxurl;
                                req.ContentType = "application/x-www-form-urlencoded";
                                req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/avif,image/webp,image/apng,*/*;q=0.8,application/signed-exchange;v=b3;q=0.9";
                                req.UserAgent = _agent;// "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                                req.CookieContainer = cookies;
                                req.ContentLength = data.Length;

                                using (Stream reqStream = req.GetRequestStream())
                                    reqStream.Write(data, 0, data.Length);

                                ssourl = null;
                                string fldparam1 = null;
                                string fldparam2 = null;
                                string fldparam3 = null;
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
                                        doc.Load(s2, Encoding.GetEncoding("UTF-8"));
                                        ssourl = doc.DocumentNode.SelectSingleNode("//form[@name='form1']").Attributes["action"].Value;
                                        fldparam1 = doc.DocumentNode.SelectSingleNode("//input[@name='fldParam1']").Attributes["value"].Value;
                                        fldparam2 = doc.DocumentNode.SelectSingleNode("//input[@name='fldParam2']").Attributes["value"].Value;
                                        fldparam3 = doc.DocumentNode.SelectSingleNode("//input[@name='fldParam3']").Attributes["value"].Value;
                                    }
                                }
                                if (!string.IsNullOrEmpty(ssourl))
                                {
                                    Thread.Sleep(1000);
                                    //Console.WriteLine(ssourl);
                                    req = (HttpWebRequest)WebRequest.Create(ssourl);
                                    req.Method = "POST";

                                    param = "";
                                    dic = new Dictionary<string, string>();
                                    dic["fldParam1"] = fldparam1;
                                    dic["fldParam2"] = fldparam2;
                                    dic["fldParam3"] = fldparam3;

                                    foreach (string key in dic.Keys)
                                        param += String.Format("{0}={1}&", key, dic[key]);
                                    param = param.Substring(0, param.Length - 1);
                                    Console.WriteLine(param);
                                    data = Encoding.ASCII.GetBytes(param);


                                    col = req.Headers;
                                    col.Add("Accept-Encoding", "gzip, deflate, br");
                                    col.Add("Accept-Language", "ja,en-US;q=0.9,en;q=0.8");
                                    col.Add("Upgrade-Insecure-Requests", "1");
                                    col.Add("Cache-Control", "max-age=0");
                                    col.Add("Origin", "https://trade.smbcnikko.co.jp");

                                    req.Host = "nikkofxgweb.smbcnikko.co.jp";
                                    req.KeepAlive = true;
                                    req.Referer = "https://trade.smbcnikko.co.jp/";
                                    req.ContentType = "application/x-www-form-urlencoded";
                                    req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/avif,image/webp,image/apng,*/*;q=0.8,application/signed-exchange;v=b3;q=0.9";
                                    req.UserAgent = _agent;// "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                                    req.CookieContainer = cookies;
                                    req.ContentLength = data.Length;

                                    using (Stream reqStream = req.GetRequestStream())
                                        reqStream.Write(data, 0, data.Length);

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
                                            if (text != "")
                                            {
                                                if (text.IndexOf("エラー") > 0)
                                                {
                                                    Host.AddErrorHistory(Name + "ログインに失敗しました。ログアウトして再度ログインを試みます。");
                                                    logout();
                                                    Console.WriteLine("retry login after logoff");
                                                    Thread.Sleep(3000);
                                                    continue;

                                                }
                                            }
                                            _userid = fldparam2;
                                            break;
                                        }
                                    }
                                }

                            }
                        }

                    }
                }
            }
            catch (Exception e)
            {
                log.Debug("Error:" + e.Message);
                return e.Message;
            }

            log.Debug("End");
            if (!string.IsNullOrEmpty(_userid))
            {
                return null;
            }
            return "ログインエラー"; 
        }



        private void ordertimerProc(object obj)
        {
            if (latest_rate != 0) {
                latest_busy = true;
                decimal rate = latest_rate;
                if (latest_symbol.Substring(latest_symbol.Length - 3, 3) == "JPY")
                {
                    rate -= 1;
                }
                else
                {
                    rate -= 0.01M;
                }
#if !DEMO
                OrderResult res =  QueryNewOrder(latest_symbol, 1, SELL, CBase.LIMIT, 0, rate, 0, null);
                log.Info("dummy order:"+latest_symbol+"-"+rate);
#endif
                latest_busy = false;
            }
        }

        private bool logout()
        {
            log.Debug("Start");
            if (cookies != null)
            {

                try
                {
                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create("https://trade.smbcnikko.co.jp/Logout/EE8CK0308630/login/ipan_logout/exec");
                    req.Method = "GET";

                    WebHeaderCollection col = req.Headers;
                    col.Add("Accept-Encoding", "gzip, deflate, br");
                    col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                    col.Add("Upgrade-Insecure-Requests", "1");

                    req.KeepAlive = true;
                    req.Host = "trade.smbcnikko.co.jp";
                    req.Referer = "https://trade.smbcnikko.co.jp/Login/0/login/ipan_web/exec";

                    req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/avif,image/webp,image/apng,*/*;q=0.8,application/signed-exchange;v=b3;q=0.9";
                    req.UserAgent = _agent;// "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                    req.CookieContainer = cookies;

#pragma warning disable CS0219 // 変数 'fxurl' は割り当てられていますが、その値は使用されていません
                    string fxurl = null;
#pragma warning restore CS0219 // 変数 'fxurl' は割り当てられていますが、その値は使用されていません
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
                        }
                    }

                }
                catch (Exception e)
                {
                    log.Error("LOg off error:" + e.Message);
                    return false;
                }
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
        private ErrorInfo ConvertToErrorInfo(int code, string message)
        {
            ErrorInfo info = new ErrorInfo();
            info.Message = message;
            info.Code = code;
            return info;
        }

        private void heartbeatProc(object obj)
        {
            if (quote != null)
            {
                quote.GetOrderList(1);
            }
        }



    }
}
