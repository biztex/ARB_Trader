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
using HtmlAgilityPack;
using Newtonsoft.Json;
using System.Collections.Specialized;
using Newtonsoft.Json.Linq;
using System.IO.Compression;
using System.Collections;
using System.Reflection;
//using WebSocket4Net;


namespace PluginLightFX
{
    public class PositionInfo
    {
        public string Id { get; set; }
        public decimal Rate { get; set; }
        public long Time { get; set; }
        public int Lots { get; set; }
        public int Side { get; set; }
        public bool Valid { get; set; }

        public PositionInfo()
        {
            Valid = false;
        }

        public void set(string id, int side, int lots, decimal rate, long time, bool valid)
        {
            Id = id;
            Side = (side==1)? CBase.BUY:CBase.SELL;
            Lots = lots / 10000;
            Rate = rate;
            Time = time;
            Valid = valid;

        }

    }
    public class Main : PluginBase.CBase, PluginBase.IClient

    {
        log4net.ILog log = log4net.LogManager.GetLogger(System.Reflection.MethodBase.GetCurrentMethod().DeclaringType);

        public  Dictionary<int, string> _idToSymbol = new Dictionary<int, string>();
        public  Dictionary<string, int> _symbolToId = new Dictionary<string, int>();
        //public  Dictionary<string, JToken> _tokenToResult = new Dictionary<string, JToken>();
        public  Dictionary<int, PositionInfo> _symbolIdToPosition= new Dictionary<int, PositionInfo>();
        //private bool _demo = true;
        //public Dictionary<int, int> _lots = new Dictionary<int, int>();
        //public Dictionary<int, int> _sides = new Dictionary<int, int>();
        private System.Threading.Timer heartbeatTimer;
#pragma warning disable CS0414 // フィールド 'Main.jsessionid' が割り当てられていますが、値は使用されていません
        private string jsessionid = null;
#pragma warning restore CS0414 // フィールド 'Main.jsessionid' が割り当てられていますが、値は使用されていません
        //private string secureKey = null;
        private ManualResetEvent _orevent = new ManualResetEvent(false);
        //private string _id;
        //private string _password;
        private System.Random rand;
        private string location = "";
        protected string csrf_token;
        protected string csrf_name;
        private Quote quote = null;
        private long _counter;
        private string caslocation;
        private int beatCount;
        public int _symbolid;


        public Dictionary<string, int> _errorToCode = new Dictionary<string, int>()
        {
                    {"rejected",  OrderResult.ERROR_SLIPPED},
                    {"insufficient_margin",  OrderResult.ERROR_SHORTAGE},
                    {"VALIDATION",  OrderResult.ERROR_INVALIDRATE}
                    //{"",  OrderResult.ERROR_CONCURRENT},
                    //{"",  OrderResult.ERROR_REJECTED}
        };
        public Dictionary<int, string> _codeToMessgae = new Dictionary<int, string>()
        {
            {OrderResult.ERROR_INVALIDRATE, "レート情報に問題があります"},
            { OrderResult.ERROR_SLIPPED, "レートがスリッページの範囲外でした"},
            {OrderResult.ERROR_SHORTAGE, "証拠金不足です"},
            {OrderResult.ERROR_CONCURRENT, "注文の頻度が高すぎます"},
            {OrderResult.ERROR_NOPOSISION, "建玉が存在しません"},
            {OrderResult.ERROR_REJECTED, "現在取引が規制されています"}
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
                _idToSymbol.Add(6, "CHFJPY");
                _idToSymbol.Add(7, "CADJPY");
                _idToSymbol.Add(8, "ZARJPY");
                _idToSymbol.Add(9, "EURUSD");
                _idToSymbol.Add(10, "GBPUSD");
                _idToSymbol.Add(11, "AUDUSD");
                _idToSymbol.Add(12, "NZDUSD");
                _idToSymbol.Add(13, "EURGBP");
                _idToSymbol.Add(14, "EURAUD");
                _idToSymbol.Add(15, "GBPAUD");
                _idToSymbol.Add(16, "USDCHF");
                _idToSymbol.Add(17, "EURCHF");
                _idToSymbol.Add(18, "GBPCHF");

 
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
#if CORPORATION
               return "みんなのFX(法人)";
#else
                return "LIGHT FX";
#endif
            }
        }
        override

        public string Prefix
        {
            get
            {
                return "LIGHTFX";
            }
        }
        override
        public int QuoterId
        {
            get
            {
                return Brokers.LIGHTFX | Brokers.OTHER;
            }
        }

        public bool Tradable { get { return false; } }
        override
        protected string Start(List<string> symbols, string id, string password, bool dm, bool closeall, bool dmy)
        {
            log.Info("Start");
            //_lots.Clear();
            //_sides.Clear();
            //_demo = dm;
            _dummy = dmy;
            _closeall = closeall;
            string res = login(id, password);
            if (res != null)
            {
                Host.SetError(Name + "のログインに失敗しました。" + " - " + res);
                log.Error("Login Failed:" + id + "-" + password);
                return res;
            }
            Host.AddInfoHistory(Name + "にログインしました。");


            CookieCollection cc = cookies.GetCookies(new Uri("https://fxtrader.lightfx.jp/express/"));

            foreach (System.Net.Cookie cookie in cc)
            {
                if (cookie.Name.Equals(csrf_name))
                {
                    csrf_token = cookie.Value;
                    log.Info("csrf_token=" + csrf_token);
                }
            }


            _counter = CBase.GetCurrentMilli();

            try
            {
                getWebInfo("https://fxtrader.lightfx.jp/express/rest/utility/bootstrap?_=", false);
                //getWebInfo("https://fxtrader.lightfx.jp/express/rest/trading/position/statement?_=", false);
                getWebInfo("https://fxtrader.lightfx.jp/express/rest/pricing/chart/charts?symbolId=1&chartType=1&limit=200&_=", false);
                getWebInfo("https://fxtrader.lightfx.jp/express/rest/common/indicators?_=", false);
                getWebInfo("https://fxtrader.lightfx.jp/express/rest/common/news?_=", false);
            }
            catch (Exception e)
            {
                log.Error("LOg off error:" + e.Message);

            }

            _brokerid = ID;
            quote = new Quote(cookies, csrf_token, csrf_name, Host, ID, this);

            beatCount = 0;
            heartbeatTimer = new System.Threading.Timer(heartbeatProc, null, 0, 3000);

            log.Debug("End");
            return null;
        }
        override
        public void Stop()
        {
            log.Info("Start");
            heartbeatTimer.Dispose();
            if(quote != null)
            {
                quote.Stop();
                logoff();
            }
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
            _symbolIdToPosition.Clear();
            string param = "";
            string url;
            string token = Guid.NewGuid().ToString();
            _symbolid = _symbolToId[symbol];
            param += "symbolId="+ _symbolid+"&";
            param += "side=" + ((side==BUY)? "1" :"-1") + "&";
            param += "volume=" + (lots * 10000).ToString() + "&";
            param += "type=instant&";
            param += "quoteId=" + extra + "&";
            param += "twoWay=false&";
            string cnt = symbol.Substring(symbol.Length - 3, 3);
            if(cnt == "JPY")
            {
                param += $"slippage={slip*0.01M}&";

            }
            else
            {
                param += $"slippage={slip * 0.0001M}&";

            }

            param += "token=" + token + "&";
            param += "x=" + rand.Next(600, 800).ToString() + "&";
            param += "y=" + rand.Next(800, 1000).ToString() + "&";
            url = "https://fxtrader.lightfx.jp/express/rest/trading/order/instant/place";
            log.Info("params=" +param);
            JToken  result = null;

            using (HttpWebResponse res = Order2(url, param, symbol))
            {

                try
                {
                    using (Stream resStream = res.GetResponseStream())
                    using (var reader = new StreamReader(resStream, Encoding.GetEncoding("utf-8")))
                    {
                        result = JObject.Parse(reader.ReadLine());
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
                    JToken key = result.SelectToken("key");
                    if (key != null)
                    {
                        if (key.ToString() == "success")
                        {
                            int count = 100;
                            PositionInfo pinfo = null;
                            //count = 100;
                            result = null;
                            while (count-- > 0)
                            {
                                if (_symbolIdToPosition.TryGetValue(_symbolid, out pinfo))
                                {
                                    if (pinfo.Valid)
                                    {
                                        pinfo.Valid = false;
                                        break;
                                    }
                                }
                                Thread.Sleep(100);
                            }
                            if (pinfo != null)
                            {
                                if (pinfo.Id == "none")
                                {
                                    log.Error("order rejected");
                                    or.Error = new List<ErrorInfo>();
                                    or.Error.Add(ConvertToErrorInfo(OrderResult.ERROR_OTHER, "注文できませんでした。"));

                                }
                                else
                                {
                                    Console.WriteLine("pinfo.id=" + pinfo.Id);
                                    or.Date = DateTime.Now;

                                    or.Contracts = new List<ContractInfo>();
                                    ContractInfo con = new ContractInfo();
                                    con.Lots = pinfo.Lots;
                                    con.Rate = pinfo.Rate;
                                    or.Contracts.Add(con);
                                    or.Status = OrderResult.STAUS_OK;
                                }
                            }
                            else 
                            {
                                log.Error("Result None");
                                Debug.WriteLine("Result None");
                                or.Error = new List<ErrorInfo>();
                                or.Error.Add(ConvertToErrorInfo(OrderResult.ERROR_OVERTIME, "結果を取得できませんでした。"));

                            }
                        }
                        else
                        {
                            or.Error = new List<ErrorInfo>();
                            or.Error.Add(ConvertToErrorInfo(key.ToString()));
                        }
                    }
                    else
                    {
                        or.Error = new List<ErrorInfo>();
                        JToken t = result.SelectToken("type");
                        if (t != null)
                        {

                            or.Error.Add(ConvertToErrorInfo(t.ToString()));
                        } else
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
            int symbolid = _symbolToId[symbol];

            OrderResult or = new OrderResult();
            or.Status = OrderResult.STAUS_ERROR;
            PositionInfo pinfo = null;
            int count = 100;
            while (count-- > 0)
            {
                if (_symbolIdToPosition.TryGetValue(symbolid, out pinfo))
                {
                    break;
                }
                Thread.Sleep(100);
            }

            if (pinfo != null)
            {
                string param = "";
                string url = "";
                string refer = "";
                string token = Guid.NewGuid().ToString();
                if (slip >= 99 || _closeall)
                {
                    param += "symbolId=" + symbolid + "&";
                    param += "contractIds=" + pinfo.Id + "&";
                    param += "side=" + ((pinfo.Side == BUY) ? "-1" : "1") + "&";
                    param += "quoteId=" + extra + "&";
                    param += "token=" + token + "&";
                    param += "x=" + rand.Next(600, 800).ToString() + "&";
                    param += "y=" + rand.Next(800, 1000).ToString() + "&";
                    url = "https://fxtrader.lightfx.jp/express/rest/trading/order/bulk/urgency";
                    refer = $"https://fxtrader.lightfx.jp/express/position/list?side=0&symbolId={symbolid}";
                }
                else
                {
                    param += "symbolId=" + _symbolid + "&";
                    param += "side=" + ((side == BUY) ? "-1" : "1") + "&";
                    param += "volume=" + (lots * 10000).ToString() + "&";
                    param += "type=instant&";
                    param += "quoteId=" + extra + "&";
                    param += "twoWay=false&";
                    string cnt = symbol.Substring(symbol.Length - 3, 3);
                    if (cnt == "JPY")
                    {
                        param += $"slippage={slip * 0.01M}&";

                    }
                    else
                    {
                        param += $"slippage={slip * 0.0001M}&";

                    }
                    param += "token=" + token + "&";
                    param += "x=" + rand.Next(600, 800).ToString() + "&";
                    param += "y=" + rand.Next(800, 1000).ToString() + "&";

                    url = "https://fxtrader.lightfx.jp/express/rest/trading/order/instant/place";
                    refer = $"https://fxtrader.lightfx.jp/express/place/streaming?symbolId={symbolid}";
                }
                Console.WriteLine("params=" + param);
                log.Info("params=" + param);
                JToken result = null;

                using (HttpWebResponse res = Order2(url, param, refer))
                {

                    try
                    {
                        using (Stream resStream = res.GetResponseStream())
                        using (var reader = new StreamReader(resStream, Encoding.GetEncoding("utf-8")))
                        {
                            result = JObject.Parse(reader.ReadLine());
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
                    if (result != null)
                    {
                        log.Info("Result1:" + result.ToString());
                        Console.WriteLine("Result1:" + result.ToString());
                        JToken key = result.SelectToken("key");
                        if (key != null)
                        { 
                            if (key.ToString() == "success")
                            {
                                count = 20;
                                result = null;
                                while (count-- > 0)
                                {
                                    using (HttpWebResponse res = getWebInfo("https://fxtrader.lightfx.jp/express/rest/trading/executions?limit=30&queryTense=1&_=", true))
                                    {
                                        try
                                        {
                                            using (Stream resStream = res.GetResponseStream())
                                            using (var reader = new StreamReader(resStream, Encoding.GetEncoding("utf-8")))
                                            {
                                                result = JObject.Parse(reader.ReadLine());
                                            }
                                        }
                                        catch (Exception e)
                                        {
                                            log.Error("Result Error:" + e.Message);
                                            Debug.WriteLine("Result Error:" + e.Message);
                                        }
                                    }



                                    if (result != null)
                                    {
                                        try
                                        {
                                            log.Info("Result2:" + result.ToString());
                                            Console.WriteLine("Result2:" + result.ToString());
                                            JArray executions = (JArray)result.SelectToken("data");
                                            foreach (JToken exec in executions)
                                            {
                                                string com = exec.SelectToken("commission").ToString();
                                                if (com != null)//決済
                                                {
                                                    string contractId = exec.SelectToken("contractId").ToString();
                                                    if (contractId == pinfo.Id)
                                                    {
                                                        or.Date = DateTime.Now;

                                                        or.Contracts = new List<ContractInfo>();
                                                        ContractInfo con = new ContractInfo();
                                                        con.Lots = (int)(exec.SelectToken("volume")) / 10000;
                                                        con.Rate = (decimal)exec.SelectToken("price");
                                                        or.Contracts.Add(con);
                                                        if (slip >= 99 || _closeall)
                                                        {
                                                            int cside = ((int)exec.SelectToken("side") == 1) ? CBase.SELL : CBase.BUY;
                                                            if (cside==side)
                                                            {
                                                                or.Status = OrderResult.STAUS_OK;
                                                            }
                                                            else
                                                            {
                                                                log.Error("rev side position");
                                                                Debug.WriteLine("rev side position");
                                                                or.Error = new List<ErrorInfo>();
                                                                or.Error.Add(ConvertToErrorInfo(OrderResult.ERROR_NOPOSISION, "逆向きの建玉を決済しました"));
                                                                if (result != null)
                                                                {
                                                                    log.Error("Result:" + result.ToString());
                                                                }

                                                            }
                                                        }
                                                        else
                                                        {
                                                            or.Status = OrderResult.STAUS_OK;

                                                        }
                                                        return or;

                                                    }
                                                }
                                            }
                                            if (or.Contracts == null)
                                            {
                                                log.Error("execution result none");
                                                Debug.WriteLine("execution result none");
                                                //or.Error = new List<ErrorInfo>();
                                                //or.Error.Add(ConvertToErrorInfo(OrderResult.ERROR_OVERTIME, "結果を取得できませんでした。"));
                                                //if (result != null)
                                                //{
                                                  //  log.Error("Result:" + result.ToString());
                                                //}

                                            }

                                        }
#pragma warning disable CS0168 // 変数 'e' は宣言されていますが、使用されていません
                                        catch (Exception e)
#pragma warning restore CS0168 // 変数 'e' は宣言されていますが、使用されていません
                                        {
                                            log.Error("execution result miss");
                                            Debug.WriteLine("execution result miss");
                                            //or.Error = new List<ErrorInfo>();
                                            //or.Error.Add(ConvertToErrorInfo(OrderResult.ERROR_OTHER, "結果の分析失敗しました。"));
                                            if (result != null)
                                            {
                                                log.Error("Result:" + result.ToString());
                                            }

                                        }
                                    }
                                    else
                                    {
                                        log.Error("Result None");
                                        Debug.WriteLine("Result None");
                                        //or.Error = new List<ErrorInfo>();
                                        //or.Error.Add(ConvertToErrorInfo(OrderResult.ERROR_OVERTIME, "結果を取得できませんでした。"));
                                        if (result != null)
                                        {
                                            log.Error("Result:" + result.ToString());
                                        }

                                    }
                                    Thread.Sleep(500);

                                }
                                //if (or.Contracts == null)
                                {
                                    log.Error("execution result none");
                                    Debug.WriteLine("execution result none");
                                    or.Error = new List<ErrorInfo>();
                                    or.Error.Add(ConvertToErrorInfo(OrderResult.ERROR_OVERTIME, "結果を取得できませんでした。"));
                                    if (result != null)
                                    {
                                        log.Error("Result:" + result.ToString());
                                    }

                                }
                            }
                            else
                            {
                                or.Error = new List<ErrorInfo>();
                                or.Error.Add(ConvertToErrorInfo(key.ToString()));
                            }

                        }
                        else
                        {
                            or.Error = new List<ErrorInfo>();
                            JToken t = result.SelectToken("type");
                            if (t != null)
                            {

                                or.Error.Add(ConvertToErrorInfo(t.ToString()));
                            }else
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
                        if (result != null)
                        {
                            log.Error("Result:" + result.ToString());
                        }
                    }
                }
                catch (Exception e)
                {
                    log.Error("Result Serialize Error:" + e.Message);
                    Debug.WriteLine("Result Serialize Error:" + e.Message);
                    or.Error = new List<ErrorInfo>();
                    or.Error.Add(ConvertToErrorInfo(OrderResult.ERROR_OTHER, "応答の分析に失敗しました。"));
                    if(result != null)
                    {
                        log.Error("Result:" + result.ToString());
                    }
                }
            }
            else
            {
                log.Error("no position");
                Debug.WriteLine("no position");
                or.Error = new List<ErrorInfo>();
                or.Error.Add(ConvertToErrorInfo(OrderResult.ERROR_NOPOSISION, "建玉がありません"));

            }
            return or;
        }
        public HttpWebResponse Order2(string url, string dic, string refer)
        {
            log.Debug("Start");

            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "POST";

            string param = dic;

            byte[] data = Encoding.ASCII.GetBytes(param);

            req.Accept = "application/json, text/javascript, */*; q=0.01";
            req.ContentType = "application/x-www-form-urlencoded; charset=UTF-8";

            WebHeaderCollection col = req.Headers;
            col.Add("Accept-Encoding", "gzip, deflate, br");
            col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
            col.Add("Pragma", "no-cache");
            col.Add("X-Requested-With", "XMLHttpRequest");
            col.Add("Origin", "https://fxtrader.lightfx.jp");
            col.Add("X-Csrf-Token", csrf_token);
            col.Add("X-Requested-With", "XMLHttpRequest");

            req.CachePolicy = new HttpRequestCachePolicy(HttpRequestCacheLevel.NoCacheNoStore);
            req.KeepAlive = true;
            req.Host = "fxtrader.lightfx.jp";
            req.Referer = refer;
            req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";

            req.CookieContainer = cookies;
            req.ContentLength = data.Length;


            using (Stream reqStream = req.GetRequestStream())
            {
                reqStream.Write(data, 0, data.Length);
            }
            HttpWebResponse res = (HttpWebResponse)req.GetResponse();
            return res;
        }
#endif

         public string login(string id, string pass)
        {
            log.Debug("Start");

            if(id == null)
            {
                id = _userid;
                pass = _password;
            }
            else
            {
                _userid = id;
                _password = pass;
            }

            if (cookies != null)
            {
                logoff();
            }
            cookies = new CookieContainer();
            bool logined = false;

            //string recapres =  GetRecaptchaResponse("https://my.min-fx.tv/login");

            try
            {
                //login start
                string lt = "";
                string execution = "";
                /*HttpWebRequest req = (HttpWebRequest)WebRequest.Create("https://systrader.min-fx.tv/");
                req.Method = "GET";
                req.ContentType = "application/x-www-form-urlencoded";
                req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,;q=0.8";
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                req.KeepAlive = true;
                //req.CachePolicy = new HttpRequestCachePolicy(HttpRequestCacheLevel.NoCacheNoStore);
                WebHeaderCollection col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                col.Add("Upgrade-Insecure-Requests", "1");
                req.Host = "systrader.min-fx.tv";
                req.CookieContainer = cookies;
                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                {
                    location = res.ResponseUri.OriginalString;
                }  */
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;

                HttpWebRequest req = (HttpWebRequest)WebRequest.Create("https://my.lightfx.jp/login");
                req.Method = "GET";
                req.ContentType = "application/x-www-form-urlencoded";
                req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                req.KeepAlive = true;
                //req.CachePolicy = new HttpRequestCachePolicy(HttpRequestCacheLevel.NoCacheNoStore);
                WebHeaderCollection col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                col.Add("Upgrade-Insecure-Requests", "1");
                req.Host = "my.lightfx.jp";
                req.CookieContainer = cookies;
                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                {
                    using (Stream resStream = res.GetResponseStream())
                    {
                        Stream s2 = resStream;
                        if (res.ContentEncoding.ToLower().Contains("gzip"))
                            s2 = new GZipStream(s2, CompressionMode.Decompress);
                        else if (res.ContentEncoding.ToLower().Contains("deflate"))
                            s2 = new DeflateStream(s2, CompressionMode.Decompress);

                        HtmlAgilityPack.HtmlDocument doc = new HtmlAgilityPack.HtmlDocument();
                        doc.Load(s2);
                        lt = doc.DocumentNode.SelectSingleNode("//input[@name='lt']").Attributes["value"].Value;
                        execution = doc.DocumentNode.SelectSingleNode("//input[@name='execution']").Attributes["value"].Value;
                    }
                }
                //Console.WriteLine("recapres:"+recapres);

                //login 
                req = (HttpWebRequest)WebRequest.Create("https://my.lightfx.jp/login");
                req.Method = "POST";

                string param = "";
                var dic = new Dictionary<string, string>();
                dic["username"] = id;
                dic["password"] = pass;
               // dic["g-recaptcha-response"] = recapres;// "03AMGVjXhqpJcKoaaVndR-HoQqhq-dOmJ4Y7DjRk9M3YFz8GveuHK-jOnni45bi0nBL2Xhe1SlwSopF9RdSM7TawIwtCoElpLbTw652I3QTz3mDMhGq_l1pP1DXSuh7eBMZspgtmAe2QKrHYqBhyi_6dWQsRL-Mui18lJicMbzBZS-6jD54HqeYJKSByUVyPMHScUvDnH9AMMm7gT47J6VS23Fm5YGrT_Q_Zkfe5xeBCZScdyxe7s9mCJFx5mS5_x34HJ7ml4mlYQTbrgbyJO6JPCiqQTbKQbhRQ";

                dic["lt"] = lt;
                dic["execution"] = execution;
                dic["_eventId"] = "submit";

                foreach (string key in dic.Keys)
                    param += String.Format("{0}={1}&", key, dic[key]);

                byte[] data = Encoding.ASCII.GetBytes(param);

                req.ContentType = "application/x-www-form-urlencoded";
                req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                req.KeepAlive = true;
                req.CachePolicy = new HttpRequestCachePolicy(HttpRequestCacheLevel.NoCacheNoStore);
                req.AllowAutoRedirect = false;
                col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                col.Add("Origin", "https://my.lightfx.jp");
                req.Host = "my.lightfx.jp";
                req.Referer = "https://my.lightfx.jp/login";
                req.CookieContainer = cookies;
                req.ContentLength = data.Length;

                using (Stream reqStream = req.GetRequestStream())
                    reqStream.Write(data, 0, data.Length);

                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                {
                    Thread.Sleep(200);
                    location = res.Headers.Get("location");
                    if (location == null)
                    {
                        string text = "";

                        using (Stream resStream = res.GetResponseStream())
                        {
                            Stream s2 = resStream;
                            if (res.ContentEncoding.ToLower().Contains("gzip"))
                                s2 = new GZipStream(s2, CompressionMode.Decompress);
                            else if (res.ContentEncoding.ToLower().Contains("deflate"))
                                s2 = new DeflateStream(s2, CompressionMode.Decompress);
                            using (var reader = new StreamReader(s2, Encoding.GetEncoding("UTF-8")))
                                text += reader.ReadToEnd();
                        }
                        return "My Pageに入れません。承諾画面等が出ていないか確認してください。";
                    }
                }
                Console.WriteLine("0:"+location);

                req = (HttpWebRequest)WebRequest.Create(location);
                req.Method = "GET";
                req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                req.KeepAlive = true;
                req.CachePolicy = new HttpRequestCachePolicy(HttpRequestCacheLevel.NoCacheNoStore);
                col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, sdch, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                col.Add("Upgrade-Insecure-Requests", "1");
                req.Host = "my.lightfx.jp";
                req.Referer = location;
                req.CookieContainer = cookies;

                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                {
                    Thread.Sleep(200);
                    location = res.ResponseUri.AbsoluteUri;//.OriginalString;   //mypage
                }
                Console.WriteLine("1");
                req = (HttpWebRequest)WebRequest.Create(location);    //login
                req.Method = "GET";
                req.ContentType = "application/x-www-form-urlencoded";
                req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                req.KeepAlive = true;
                //req.CachePolicy = new HttpRequestCachePolicy(HttpRequestCacheLevel.NoCacheNoStore);
                col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                col.Add("Upgrade-Insecure-Requests", "1");
                req.Host = "my.lightfx.jp";
                req.CookieContainer = cookies;
#pragma warning disable CS0219 // 変数 'text2' は割り当てられていますが、その値は使用されていません
                string text2 = "";
#pragma warning restore CS0219 // 変数 'text2' は割り当てられていますが、その値は使用されていません
                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                {
                    using (Stream resStream = res.GetResponseStream())
                    {
                        Stream s2 = resStream;
                        if (res.ContentEncoding.ToLower().Contains("gzip"))
                            s2 = new GZipStream(s2, CompressionMode.Decompress);
                        else if (res.ContentEncoding.ToLower().Contains("deflate"))
                            s2 = new DeflateStream(s2, CompressionMode.Decompress);

                         Thread.Sleep(200);
                        HtmlAgilityPack.HtmlDocument doc = new HtmlAgilityPack.HtmlDocument();
                        doc.Load(s2);
                           List<HtmlNode> hrefs = doc.DocumentNode.SelectNodes("//a").ToList<HtmlNode>();
                        foreach(HtmlNode hn in hrefs)
                        {
                            string href = hn.GetAttributeValue("href", "");
                            if (href.IndexOf("express") != -1)
                            {
                                caslocation = href;
                            }
                        }
                    }
                }


                Console.WriteLine("2");

                string jslocation = null;

                req = (HttpWebRequest)WebRequest.Create(caslocation);//cas?...
                req.Method = "GET";
                req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,image/apng,*/*;q=0.8,application/signed-exchange;v=b3";
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                req.KeepAlive = true;
                req.CachePolicy = new HttpRequestCachePolicy(HttpRequestCacheLevel.NoCacheNoStore);
                col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                col.Add("Upgrade-Insecure-Requests", "1");
                col.Add("Sec-Fetch-Mode","navigate");
                col.Add("Sec-Fetch-Site","same-site");
                col.Add("Sec-Fetch-User","?1");
                req.Host = "fxtrader.lightfx.jp";
                req.Referer = "https://my.lightfx.jp/mypage/index";
                req.CookieContainer = cookies;
                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                {
                    //location = res.ResponseUri.OriginalString;
                    log.Debug("res:" + res.StatusDescription);
                    Thread.Sleep(200);
                    using (Stream sr = res.GetResponseStream())
                    {
                        HtmlAgilityPack.HtmlDocument doc = new HtmlAgilityPack.HtmlDocument();
                        doc.Load(sr);
                        List<HtmlNode> scripts = doc.DocumentNode.SelectNodes("//script").ToList<HtmlNode>();
                        foreach (HtmlNode hn in scripts)
                        {
                            string src = hn.GetAttributeValue("src", "");
                            if (src.IndexOf("erebor") != -1)
                            {
                                jslocation = src;
                                break;
                            }
                        }
                    }
                }

                /*Console.WriteLine("3");

                req = (HttpWebRequest)WebRequest.Create(location);
                req.Method = "GET";
                req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,image/apng,;q=0.8,application/signed-exchange;v=b3";
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                req.KeepAlive = true;
                req.CachePolicy = new HttpRequestCachePolicy(HttpRequestCacheLevel.NoCacheNoStore);
                col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                col.Add("Upgrade-Insecure-Requests", "1");
                col.Add("Sec-Fetch-Site","cross-site");
                req.Host = "fxtrader.lightfx.jp";
                req.Referer = "https://my.lightfx.jp/mypage/index";
                req.CookieContainer = cookies;

                string jslocation = null;
                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                {

                    //location = res.ResponseUri.OriginalString;
                    log.Debug("res:" + res.StatusDescription);
                    Thread.Sleep(200);
                    using (Stream sr = res.GetResponseStream())
                    {
                        HtmlAgilityPack.HtmlDocument doc = new HtmlAgilityPack.HtmlDocument();
                        doc.Load(sr);
                        List<HtmlNode> scripts = doc.DocumentNode.SelectNodes("//script").ToList<HtmlNode>();
                        foreach (HtmlNode hn in scripts)
                        {
                            string src = hn.GetAttributeValue("src", "");
                            if (src.IndexOf("erebor") != -1)
                            {
                                jslocation = src;
                                break;
                            }
                        }
                    }

                }*/
                if(jslocation != null)
                {
                    using (HttpWebResponse res = getWebInfo2("https://fxtrader.lightfx.jp/express/" + jslocation, true))
                    {
                        try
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
                                string src = doc.DocumentNode.InnerHtml;
                                int p = src.IndexOf("CSRF_TOKEN_KEY=");
                                if(p!= -1)
                                {
                                    src = src.Substring(p,128);
                                    int s = src.IndexOf("\"");
                                    src = src.Substring(s + 1);
                                    int e = src.IndexOf("\"");
                                    csrf_name = src.Substring(0, e);
                                    log.Info("csrf_name=" + csrf_name);
                                    logined = true;
                                }
                            }
                        }
                        catch (Exception e)
                        {
                            log.Error("Result Error:" + e.Message);
                            Debug.WriteLine("Result Error:" + e.Message);
                        }
                    }


                }
                else{
                    log.Error("Log on error:jslocation is null");
                    return "My Pageに入れません。承諾画面等が出ていないか確認してください。";
                }

            }
            catch (Exception e)
            {
                log.Error("LOg on error:" + e.Message+"|"+e.StackTrace);
                return e.Message;

            }
            log.Debug("End");
             return (logined) ? null : "MISS";



        }

        public bool logoff()
        {
            log.Debug("Start");
            if (cookies != null)
            {

                try
                {
                    string url = "https://my.lightfx.jp/logout?service=" + HttpUtility.UrlEncode(caslocation) + "&_=" + CBase.GetCurrentMilli().ToString();
                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                    req.Method = "GET";

                    req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
                    req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                    req.KeepAlive = true;
                    req.CachePolicy = new HttpRequestCachePolicy(HttpRequestCacheLevel.NoCacheNoStore);
                    req.AllowAutoRedirect = false;
                    WebHeaderCollection col = req.Headers;
                    col.Add("Accept-Encoding", "gzip, deflate, br");
                    col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                    col.Add("Origin", "https://fxtrader.lightfx.jp");
                    req.Host = "my.lightfx.jp";
                    req.Referer = "https://fxtrader.lightfx.jp/express/place/streaming?symbolId=1";
                    req.CookieContainer = cookies;

                    using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                    {
                        log.Info("Log offed");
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

        [MethodImpl(MethodImplOptions.Synchronized)]
        private void heartbeatProc(object obj)
        {
            try
            {
                getWebInfo("https://fxtrader.lightfx.jp/express/rest/trading/position/statement?_=", false);
                if (beatCount++ == 20)
                {
                    beatCount = 0;
                    getWebInfo("https://fxtrader.lightfx.jp/express/rest/common/indicators?_", false);
                    getWebInfo("https://fxtrader.lightfx.jp/express/rest/common/news?_=", false);

                }

            }
            catch (Exception e)
            {
                log.Error("heartbeat error:" + e.Message);

            }

        }
        private HttpWebResponse getWebInfo(string url, bool return_res)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url + _counter++);
            req.Method = "GET";
            req.Accept = "application/json, text/javascript, */*; q=0.01";
            req.ContentType = "application/x-www-form-urlencoded; charset=UTF-8";
            req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
            req.KeepAlive = true;
            WebHeaderCollection col = req.Headers;
            col.Add("Accept-Encoding", "gzip, deflate, sdch, br");
            col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
            col.Add("X-Csrf-Token", csrf_token);
            col.Add("X-Requested-With", "XMLHttpRequest");
            req.Host = "fxtrader.lightfx.jp";
            req.Referer = "https://fxtrader.lightfx.jp/express/place/streaming";
            req.CookieContainer = cookies;
            if (return_res)
            {
                return (HttpWebResponse)req.GetResponse();
            }
            using (WebResponse dummy = req.GetResponse()){
            }
            /*string src;
            using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
            {
                using (Stream resStream = res.GetResponseStream())
                {
                    Stream s2 = resStream;
                    if (res.ContentEncoding.ToLower().Contains("gzip"))
                        s2 = new GZipStream(s2, CompressionMode.Decompress);
                    else if (res.ContentEncoding.ToLower().Contains("deflate"))
                        s2 = new DeflateStream(s2, CompressionMode.Decompress);

                    HtmlAgilityPack.HtmlDocument doc = new HtmlAgilityPack.HtmlDocument();
                    doc.Load(s2);
                    src = doc.DocumentNode.InnerHtml;
                }
            } */

            return null;

        }

        private HttpWebResponse getWebInfo2(string url, bool return_res)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "GET";
            req.Accept = "application/json, text/javascript, */*; q=0.01";
            req.ContentType = "application/x-www-form-urlencoded; charset=UTF-8";
            req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
            req.KeepAlive = true;
            WebHeaderCollection col = req.Headers;
            col.Add("Accept-Encoding", "gzip, deflate");
            col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
            col.Add("X-Csrf-Token", csrf_token);
            col.Add("X-Requested-With", "XMLHttpRequest");
            req.Host = "fxtrader.lightfx.jp";
            req.Referer = "https://fxtrader.lightfx.jp/express/";
            req.CookieContainer = cookies;
            if (return_res)
            {
                return (HttpWebResponse)req.GetResponse();
            }
            using (WebResponse dummy = req.GetResponse()) { }
            return null;

        }

        private ErrorInfo ConvertToErrorInfo(int code, string message)
        {
            ErrorInfo info = new ErrorInfo();
            info.Message = message;
            info.Code = code;
            return info;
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
            string msg = null;
            _codeToMessgae.TryGetValue(info.Code, out msg);
            info.Message = (msg!=null)? msg:message;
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
