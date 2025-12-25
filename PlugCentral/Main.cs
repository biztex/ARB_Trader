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

namespace PluginCentral
{
    public class Main : PluginBase.CBase, PluginBase.IClient
    {
        log4net.ILog log = log4net.LogManager.GetLogger(System.Reflection.MethodBase.GetCurrentMethod().DeclaringType);

        public static Dictionary<int, string> _idToSymbol = new Dictionary<int, string>();
        public static Dictionary<string, int> _symbolToId = new Dictionary<string, int>();

        private string jsessionid = null;
        private System.Threading.Timer heartbeatTimer;
        private System.Threading.Timer heartbeatTimer2;
        private System.Threading.Timer orderTimer;

        public string latest_symbol;
        public decimal latest_rate=0;
        public bool latest_busy = false;

        private string _SESN = null;

        //private string orderNo;
        string _sesn = null;
        string _SID = null;

        public Dictionary<string, int> _errorToCode = new Dictionary<string, int>()
        {
            {"20014",  OrderResult.ERROR_SLIPPED},
            {"20062",  OrderResult.ERROR_SHORTAGE},
            {"20059",  OrderResult.ERROR_NOPOSISION},
            {"FXTH0104",  OrderResult.ERROR_REJECTED},
            {"FXCV0113", OrderResult.ERROR_CONCURRENT}

        };


        //private bool _demo = true;
        private Quote quote = null;

   
        public Main()
         {
            if (_idToSymbol.Count == 0)
            {

                _idToSymbol.Add(1, "USDJPY");
                _idToSymbol.Add(2, "EURJPY");
                _idToSymbol.Add(3, "EURUSD");
                _idToSymbol.Add(4, "GBPJPY");
                _idToSymbol.Add(5, "GBPUSD");
                _idToSymbol.Add(6, "CADJPY");
                _idToSymbol.Add(7, "USDCAD");
                _idToSymbol.Add(8, "AUDJPY");
                _idToSymbol.Add(9, "AUDUSD");
                _idToSymbol.Add(10, "USDCHF");
                _idToSymbol.Add(11, "NZDUSD");
                _idToSymbol.Add(12, "EURGBP");
                _idToSymbol.Add(13, "NZDJPY");
                _idToSymbol.Add(14, "CHFJPY");
                _idToSymbol.Add(15, "EURCHF");
                _idToSymbol.Add(16, "ZARJPY");
                _idToSymbol.Add(18, "GBPCHF");
                _idToSymbol.Add(20, "AUDCHF");
                _idToSymbol.Add(21, "AUDNZD");
                _idToSymbol.Add(22, "NZDCHF");
                _idToSymbol.Add(23, "CNHJPY");
                _idToSymbol.Add(24, "EURAUD");
                _idToSymbol.Add(26, "TRYJPY");
                _idToSymbol.Add(27, "GBPAUD");
            }
            if (_symbolToId.Count == 0)
            {
                foreach (KeyValuePair<int, string> kv in _idToSymbol)
                {
                    _symbolToId.Add(kv.Value, kv.Key);
                }
            }

            ConcurrentTime = 3000;
            RejectedWaitTime = 3000;

        }
        override
        public string Name
        {
            get
            {
                return "セントラル短資";
            }
        }
        override

        public string Prefix {
            get
            {
                return "CENTRAL";
            }
        }

        override
        public int SlipDigit
        {
            get
            {
                return 0;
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
                return Brokers.CENTRAL | Brokers.OTHER;
            }
        }

        public bool Tradable { get { return false; } }

        override
        protected string Start(List<string> symbols, string id, string password, bool dm, bool closeall, bool dmy)
        {
            log.Info("Start");
            Quote._idToSymbol2.Clear();
            foreach (string symbol in symbols)
            {
                log.Info("symbol:" + symbol);
                string s = symbol.Replace("/", "");
                Quote._idToSymbol2.Add(_symbolToId[s], s);
            }        
            _demo = dm;
            _dummy = dmy;
            _closeall = closeall;
            string res = login(id, password);
            if (res != null)
            {
                Host.SetError( Name + $"のログインに失敗しました。({res})");
                log.Error("Login Failed:" + id + "-" + password);
                return res;    
            }
            quote = new Quote(Host,  ID, this);
            //heartbeatTimer = new System.Threading.Timer(heartbeatProc, null, 0, 60000);
            orderTimer = new System.Threading.Timer(ordertimerProc, null, 55*60 * 1000, 55*60 * 1000);
            Host.AddInfoHistory(Name + "にログインしました。");
            log.Debug("End");
            //Thread.Sleep(2000);
           // heartbeatTimer2 = new System.Threading.Timer(heartbeatProc2, null, 0, 60000);
            return null;
        }
        override
        public void Stop()
        {
            log.Info("Start");
            if (heartbeatTimer != null)
            {
                heartbeatTimer.Dispose();
            }
            if (heartbeatTimer2 != null)
            {
                heartbeatTimer2.Dispose();
            }
            if (orderTimer != null)
            {
                orderTimer.Dispose();
            }
            if (quote != null){ 
                quote.Stop();
            }
            quote =null;
            logoff();
            Debug.WriteLine("Stoped");
        }
#if !DEMO
        [MethodImpl(MethodImplOptions.Synchronized)]
        public OrderResult QueryNewOrder(string symbol, int lots, int side, int type, int cross, decimal rate, decimal slip, string extra)
        {
            DateTime intime = DateTime.Now;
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
            string param = "";
            string url = null;
            param += "CURPAIRCD=" + _symbolToId[symbol] + "&";//symbol id
            param += "TRADELOT=" + lots.ToString() + "&";
#if DEBUG
            param += "TRADEUNIT=1000&";
#else
            param += "TRADEUNIT=1000&";
#endif
            param += "BUYSELLCD=" + (side + 1).ToString() + "&";
            param += "ORDERPRICE=" + rate.ToString() + "&";
            param += "ORDERPRICEDATETIME=" + DateTime.Now.ToString("yyyyMMddHHmmssfff000") + "&";
            if (slip < 1 && slip > 0) { slip = 1; }
            int islip = (int)slip;
            if (slip > 0) { 
                param += "SLIPPAGE=" + islip.ToString() + "&";
            }
            url = $"https://fxti.ctfx.jp/pchart-plus/app/fxti/u2031?SID={_SID}";
            Debug.WriteLine(string.Format("in2={0},out2={1}", intime.Ticks, DateTime.Now.Ticks));
            OrderResultConstruct result = null;
            using (HttpWebResponse res = Order2(url, param, symbol))
            {
                try
                {
                    using (res)
                    {
                        result = GetResult(res);
                    }
                }
                catch (Exception e)
                {
                    
                    log.Error("Result Serialize Error:" + e.Message);
                    Debug.WriteLine("Result Serialize Error:" + e.Message);
                }
            }
            OrderResult or = null;
            if (result != null)
            {
                or = new OrderResult();
                or.Status = result.status;
                if (!string.IsNullOrEmpty(result.datetime))
                {
                    or.Date = DateTime.ParseExact(result.datetime,
                                       "yyyy/MM/dd HH:mm:ss", CultureInfo.InvariantCulture);
                }
                if (result.status == OrderResult.STAUS_OK)
                {
                    or.Contracts = new List<ContractInfo>();
                    ContractInfo con = new ContractInfo();
                    con.Lots = lots;
                    con.Rate = result.price;
                    con.OrderId = result.orderno;
                    or.Contracts.Add(con);

                    //or.Positions = new List<PositionInfo>();
                }
                else
                {
                    or.Status = OrderResult.STAUS_ERROR;
                    or.Error = new List<ErrorInfo>();
                    ErrorInfo ei = ConvertToErrorInfo(result.messagecd, result.message);
                    or.Error.Add(ei);
                    if(ei.Code == OrderResult.ERROR_DISCONNECTED)
                    {
                        //Host.SetErrorAndRestart(Name + "の接続が切れましたので再接続します", 3);
                        Status = STATUS_DISCONNECTED;
                    }

                }
            }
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
            DateTime intime = DateTime.Now;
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
            decimal rate = (side == BUY)  ? bidrate : askrate;
            string param = "";
            string url = null;
            param += "ORDERNO=" + extra + "&";//symbol id
            param += "TRADELOT=" + lots.ToString() + "&";
#if DEBUG
            param += "TRADEUNIT=1000&";
#else
            param += "TRADEUNIT=1000&";
#endif
            param += "CURPAIRCD=" + _symbolToId[symbol] + "&";//symbol id
            param += "BUYSELLCD=" + ((side == BUY) ? "2" : "1").ToString() + "&";
            param += "ORDERPRICE=" + rate.ToString() + "&";
            param += "ORDERPRICEDATETIME=" + DateTime.Now.ToString("yyyyMMddHHmmssfff000") + "&";
            if (slip < 1 && slip > 0) { slip = 1; }
            if(_closeall)
            {
                slip = 99;
            }
            if (slip > 0)
            {
                param += "SLIPPAGE=" + slip.ToString() + "&";
            }
            param += "OFFSETORDERCANCELAGREEFLG=1&";

            url = $"https://fxti.ctfx.jp/pchart-plus/app/fxti/u2041?SID={_SID}";
            Debug.WriteLine(string.Format("in2={0},out2={1}", intime.Ticks, DateTime.Now.Ticks));
            OrderResultConstruct result = null;
            using (HttpWebResponse res = Order2(url, param, symbol))
            {
                try
                {
                    using (res)
                    {
                        result = GetResult(res);
                    }
                }
                catch (Exception e)
                {

                    log.Error("Result Serialize Error:" + e.Message);
                    Debug.WriteLine("Result Serialize Error:" + e.Message);
                }
            }
            OrderResult or = null;
            if (result != null)
            {
                or = new OrderResult();
                or.Status = result.status;
                if (!string.IsNullOrEmpty(result.datetime))
                {
                    or.Date = DateTime.ParseExact(result.datetime,
                                   "yyyy/MM/dd HH:mm:ss", CultureInfo.InvariantCulture);
                }
                if (result.status == OrderResult.STAUS_OK)
                {
                    or.Contracts = new List<ContractInfo>();
                    ContractInfo con = new ContractInfo();
                    con.Lots = lots;
                    con.Rate = result.price;
                    or.Contracts.Add(con);

                    //or.Positions = new List<PositionInfo>();
                }
                else
                {
                    or.Status = OrderResult.STAUS_ERROR;
                    or.Error = new List<ErrorInfo>();
                    ErrorInfo ei = ConvertToErrorInfo(result.messagecd, result.message);
                    or.Error.Add(ei);
                    if (ei.Code == OrderResult.ERROR_DISCONNECTED)
                    {
                        //Host.SetErrorAndRestart(Name + "の接続が切れましたので再接続します", 3);
                        Status = STATUS_DISCONNECTED;
                    }

                }
            }
            log.Debug("End");
            return or;
        }


        public HttpWebResponse Order2(string url, string dic, string symbol)
        {
            HttpWebResponse res = null;
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "POST";

                string param = dic;

                byte[] data = Encoding.ASCII.GetBytes(param);

                req.ContentType = "application/x-www-form-urlencoded; charset=UTF-8";
                req.Accept = "*/*";

                WebHeaderCollection col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                //col.Add("Pragma", "no-cache");
                col.Add("Origin", "https://fxti.ctfx.jp");
                col.Add("X-CTFX-Product", "pchart-plus");
                col.Add("X-Requested-With", "XMLHttpRequest");

                req.CachePolicy = new HttpRequestCachePolicy(HttpRequestCacheLevel.NoCacheNoStore);
                req.KeepAlive = true;
                req.Host = "fxti.ctfx.jp";
                req.Referer = "https://fxti.ctfx.jp/fxdirectplus/pchart-plus/app/chart.php";
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                req.ContentLength = data.Length;

                req.CookieContainer = cookies;
                //CookieCollection cc = cookies.GetCookies(new Uri((_demo) ? "https://fx-demo.click-sec.com/neo" : "https://fx.click-sec.com/neo"));

                //req.CookieContainer = new CookieContainer();// cookies;
                //req.CookieContainer.Add(cc);

                using (Stream reqStream = req.GetRequestStream())
                {
                    reqStream.Write(data, 0, data.Length);
                }

                res = (HttpWebResponse)req.GetResponse();
            }catch(Exception e)
            {
                log.Error(e.Message);
            }
            log.Debug("End");
            return res;
        }
#endif
        private OrderResultConstruct GetResult(HttpWebResponse res)
        {
            OrderResultConstruct result = new OrderResultConstruct();
            log.Debug("res:" + res.StatusDescription);
            Debug.WriteLine("res:" + res.StatusDescription);
            int flag = 0;
            using (Stream sr = res.GetResponseStream())
            {
                try
                {
                    Stream s2 = sr;
                    if (res.ContentEncoding.ToLower().Contains("gzip"))
                        s2 = new GZipStream(sr, CompressionMode.Decompress);
                    else if (res.ContentEncoding.ToLower().Contains("deflate"))
                        s2 = new DeflateStream(sr, CompressionMode.Decompress);
                    using (var reader = new StreamReader(s2, Encoding.GetEncoding("SHIFT-JIS")))
                    {


                        string line = "";
                        //line = reader.ReadToEnd();
                        while ((line = reader.ReadLine()) != null)
                        {
                            try
                            {
                                string head = line.Substring(0, 1);
                                string[] data = line.Substring(2).Split('\t');
                                if (head == "H")
                                {
                                    switch (data[0])
                                    {
                                        case "STATUS":
                                            flag = 1;
                                            break;
                                        case "DONEPRICE":
                                            flag = 2;
                                            break;
                                        case "ORDERNO1":
                                            flag = 3;
                                            break;
                                        case "REQUESTDATETIME":
                                            flag = 4;
                                            break;
                                        case "SESSIONID":
                                            flag = 5;
                                            break;
                                        case "REDIRECTURL":
                                            flag = 6;
                                            break;
                                        case "MESSAGECD":
                                            flag = 9;
                                            break;

                                    }
                                }
                                else
                                {
                                    switch (flag)
                                    {
                                        case 1:
                                            result.status = int.Parse(data[0]);
                                            break;
                                        case 2:
                                            result.price = decimal.Parse(data[0]);
                                            break;
                                        case 3:
                                            result.orderno = data[0];
                                            break;
                                        case 4:
                                            result.datetime = data[0];
                                            break;
                                        case 5:
                                            result.sessionid = data[0];
                                            break;
                                        case 6:
                                            result.redirecturl = data[0];
                                            break;
                                        case 9:
                                            result.messagecd = data[0];
                                            result.message = data[3];
                                            break;
                                    }
                                    flag = 0;

                                }
                            }
                            catch (Exception e1)
                            {
                                log.Error("getresult error1:" + e1.Message);
                            }
                        }

                    }
                }catch(Exception e)
                {
                    log.Error("getresult error:" + e.Message);
                }
            }

            return result;
        }

        private string login(string id, string pass)
        {
            log.Debug("Start");
            if (cookies != null)
            {
                logoff();
            }
            cookies = new CookieContainer();
           // bool logined = false;
            _sesn = null;
            _SID = null;
            string sessionId=null;

            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create("https://fx.ctfx.jp/mplus/interface/Mpg2010_Ctr01/request/");
                req.Method = "POST";

                string param = "";
                var dic = new Dictionary<string, string>();
                dic["USERID"] = id;
                dic["PASSWORD"] = pass;

                foreach (string key in dic.Keys)
                    param += String.Format("{0}={1}&", key, dic[key]);

                byte[] data = Encoding.ASCII.GetBytes(param);


                WebHeaderCollection col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                col.Add("X-Requested-With", "XMLHttpRequest");
                col.Add("Origin", "https://fx.ctfx.jp");

                req.Host = "fx.ctfx.jp";
                req.KeepAlive = true;
                req.Referer = "https://fx.ctfx.jp/mplus/mypage/mpg2010/";
                req.ContentType = "application/x-www-form-urlencoded";
                req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                req.CookieContainer = cookies;
                req.ContentLength = data.Length;

                using (Stream reqStream = req.GetRequestStream())
                    reqStream.Write(data, 0, data.Length);

                string url = null;
                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                {
                    log.Debug("res:" + res.StatusDescription);

                    url = res.ResponseUri.ToString();
                    CookieCollection cc = cookies.GetCookies(new Uri(url));
                    foreach (Cookie cookie in cc)
                    {
                        if (cookie.Name == "PHPSESSID")
                        {
                            jsessionid = cookie.Value;
                            log.Debug("Found PHPSESID:" + jsessionid);
                            break;
                        }
                    }
                }

                string c1 = Guid.NewGuid().ToString("N").Substring(0, 10).Replace(".","0");
                req = (HttpWebRequest)WebRequest.Create("https://fx.ctfx.jp/mplus/mypage/frm2030/?c="+c1);

                req.Method = "GET";

                string k = "frm2030" + c1;
                cookies.SetCookies(new Uri("https://fx.ctfx.jp"), k+"="+ HttpUtility.UrlEncode("{\"SYSTEMCD\":\"5\"}"));

                col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                //col.Add("Pragma", "no-cache");
                col.Add("Upgrade-Insecure-Requests","1");

                //req.CachePolicy = new HttpRequestCachePolicy(HttpRequestCacheLevel.NoCacheNoStore);
                req.KeepAlive = true;
                req.Host = "fx.ctfx.jp";
                req.Referer = "https://fx.ctfx.jp/mplus/mypage/mpg3001";

                req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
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
                            text += reader.ReadToEnd();
                    }
                }
                string c2 = Guid.NewGuid().ToString("N").Substring(0, 10).Replace(".", "0");
                req = (HttpWebRequest)WebRequest.Create("https://fx.ctfx.jp/mplus/mypage/mpg2030/?c=" + c2);

                req.Method = "GET";

                k = "mpg2030" + c2;
                cookies.SetCookies(new Uri("https://fx.ctfx.jp"), k + "=" + HttpUtility.UrlEncode("{\"SYSTEMCD\":\"5\"}"));

                col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                //col.Add("Pragma", "no-cache");
                col.Add("Upgrade-Insecure-Requests", "1");

                //req.CachePolicy = new HttpRequestCachePolicy(HttpRequestCacheLevel.NoCacheNoStore);
                req.KeepAlive = true;
                req.Host = "fx.ctfx.jp";
                req.Referer = "https://fx.ctfx.jp/mplus/mypage/frm2030/?c=" + c1;

                req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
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
                            text += reader.ReadToEnd();
                    }
                }

                req = (HttpWebRequest)WebRequest.Create("https://fx.ctfx.jp/mplus/interface/Mpg2030_Ctr01/request/");
                req.Method = "POST";

                param = "";
                dic = new Dictionary<string, string>();
                dic["INFORMATIONNO"] = "";
                dic["INFORMATIONCATEGORYCD"] = "5";

                foreach (string key in dic.Keys)
                    param += String.Format("{0}={1}&", key, dic[key]);

                data = Encoding.ASCII.GetBytes(param);

                col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                col.Add("X-Requested-With", "XMLHttpRequest");
                col.Add("Origin", "https://fx.ctfx.jp");

                req.Host = "fx.ctfx.jp";
                req.KeepAlive = true;
                req.Referer = "https://fx.ctfx.jp/mplus/mypage/mpg2030/?c="+c2;
                req.ContentType = "application/x-www-form-urlencoded";
                req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                req.CookieContainer = cookies;
                req.ContentLength = data.Length;

                using (Stream reqStream = req.GetRequestStream())
                    reqStream.Write(data, 0, data.Length);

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
                            text += reader.ReadToEnd();
                    }
                }

                req = (HttpWebRequest)WebRequest.Create("https://fx.ctfx.jp/mplus/interface/Mpg2030_Ctr02/request/");
                req.Method = "POST";

                param = "";
                data = Encoding.ASCII.GetBytes(param);

                col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                col.Add("X-Requested-With", "XMLHttpRequest");
                col.Add("Origin", "https://fx.ctfx.jp");

                req.Host = "fx.ctfx.jp";
                req.KeepAlive = true;
                req.Referer = "https://fx.ctfx.jp/mplus/mypage/mpg2030/?c=" + c2;
                req.ContentType = "application/x-www-form-urlencoded";
                req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                req.CookieContainer = cookies;
                req.ContentLength = data.Length;

                using (Stream reqStream = req.GetRequestStream())
                    reqStream.Write(data, 0, data.Length);

                string loginUrl=null;
                string akey=null;
                string encryptValue = null; 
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
                            text += reader.ReadToEnd();
                            JObject opts = JObject.Parse(text);
                            JToken token = opts.SelectToken("RESULT");
                            loginUrl = token.SelectToken("URL").ToString();
                            akey = token.SelectToken("AKEY").ToString();
                            encryptValue = token.SelectToken("EncryptValue").ToString();
                        }
                    }
                }
                if (loginUrl != null)
                {
                    req = (HttpWebRequest)WebRequest.Create(loginUrl);// "https://fx.ctfx.jp/smof_pcWeb/servlet/loginplus");
                    req.Method = "POST";

                    param = "";
                    dic = new Dictionary<string, string>();
                    dic["URL"] = loginUrl;
                    dic["AKEY"] = akey;
                    dic["EncryptValue"] = encryptValue;

                    foreach (string key in dic.Keys)
                        param += String.Format("{0}={1}&", key, dic[key]);

                    data = Encoding.ASCII.GetBytes(param);

                    col = req.Headers;
                    col.Add("Accept-Encoding", "gzip, deflate, br");
                    col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                    col.Add("Cache-Control", "max-age=0");
                    col.Add("Origin", "https://fx.ctfx.jp");
                    col.Add("Upgrade-Insecure-Requests", "1");

                    req.Host = "fx.ctfx.jp";
                    req.KeepAlive = true;
                    req.Referer = "https://fx.ctfx.jp/mplus/mypage/mpg2030/?c=" + c2;
                    req.ContentType = "application/x-www-form-urlencoded";
                    req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
                    req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                    req.CookieContainer = cookies;
                    req.ContentLength = data.Length;

                    using (Stream reqStream = req.GetRequestStream())
                        reqStream.Write(data, 0, data.Length);
                    bool doubleLogin = false;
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
                            using (var reader = new StreamReader(s2, Encoding.GetEncoding("Shift_JIS")))
                                text += reader.ReadToEnd();
                            if (text.IndexOf("同時ログイン警告") != -1)
                            {
                                doubleLogin = true;
                            }
                        }
                    }

                    if (doubleLogin)
                    {
                        log.Info("Double Loginned");
                    }
                    req = (HttpWebRequest)WebRequest.Create("https://fx.ctfx.jp/smof_pcWeb/servlet/com.central_tanshifx.smof.pcweb.pcw001.servlet.PCW00102");
                    req.Method = "POST";

                    param = "";
                    dic = new Dictionary<string, string>();
                    dic["AKEY"] = "PCW00121.PCW00102";
                    dic["SESN"] = "";
                    dic["RKEY"] = "";
                    dic["MKEY"] = "";
                    dic["SIDX"] = "";
                    dic["JSPG"] = "PCW00121";
                    dic["CRPG"] = "0";
                    dic["SID"] = "";
                    dic["TUG"] = "";
                    dic["LTC"] = "";
                    dic["ViewOnlyFlg"] = "";
                    dic["MyPageFlg"] = "1";
                    dic["EncryptValue"] = encryptValue;

                    foreach (string key in dic.Keys)
                        param += String.Format("{0}={1}&", key, dic[key]);

                    data = Encoding.ASCII.GetBytes(param);

                    col = req.Headers;
                    col.Add("Accept-Encoding", "gzip, deflate, br");
                    col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                    col.Add("Cache-Control", "max-age=0");
                    col.Add("Origin", "https://fx.ctfx.jp");
                    col.Add("Upgrade-Insecure-Requests", "1");

                    req.Host = "fx.ctfx.jp";
                    req.KeepAlive = true;
                    req.Referer = "https://fx.ctfx.jp/smof_pcWeb/servlet/loginplus";
                    req.ContentType = "application/x-www-form-urlencoded";
                    req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
                    req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                    req.CookieContainer = cookies;
                    req.ContentLength = data.Length;

                    using (Stream reqStream = req.GetRequestStream())
                        reqStream.Write(data, 0, data.Length);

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
                            _sesn = doc.DocumentNode.SelectSingleNode("//input[@name='SESN']").Attributes["value"].Value;
                            _SID = doc.DocumentNode.SelectSingleNode("//input[@name='SID']").Attributes["value"].Value;
                        }
                    }
                    if (_sesn != null && _SID !=null)
                    {
                        LoadTradePage("PCW00102.PCW00501", _sesn, "https://fx.ctfx.jp/smof_pcWeb/servlet/com.central_tanshifx.smof.pcweb.pcw005.servlet.PCW00501", true);
                        LoadTradePage("PCW00501.PCW00511", _sesn, "https://fx.ctfx.jp/smof_pcWeb/servlet/com.central_tanshifx.smof.pcweb.pcw005.servlet.PCW00501", false);
                        LoadTradePage("PCW00501.PCW00521", _sesn, "https://fx.ctfx.jp/smof_pcWeb/servlet/com.central_tanshifx.smof.pcweb.pcw005.servlet.PCW00501", false);
                        LoadTradePage("PCW00501.PCW00601", _sesn, "https://fx.ctfx.jp/smof_pcWeb/servlet/com.central_tanshifx.smof.pcweb.pcw006.servlet.PCW00601", false);
                        LoadMainPage("PCW00601.PCW04701", _sesn, "047", "04701", "pcw005.servlet.PCW00501?AKEY=PCW00501.PCW00601");
                        LoadMainPage("PCW00601.PCW04711", _sesn, "047", "04711", "pcw005.servlet.PCW00501?AKEY=PCW00501.PCW00601");
                        LoadMainPage("PCW00601.PCW04721", _sesn, "047", "04721", "pcw005.servlet.PCW00501?AKEY=PCW00501.PCW00601");
                        heartbeatTimer = new System.Threading.Timer(heartbeatProc, null,0 , 60000);
                        heartbeatTimer2 = new System.Threading.Timer(heartbeatProc2, null, 0, 60000);

                        Thread.Sleep(1000);

                        url = $"https://fxti.ctfx.jp/smof/servlet/r3102;jsessionid={_sesn}?SID={_SID}";
                        req = (HttpWebRequest)WebRequest.Create(url);

                        req.Method = "GET";

                        col.Add("Accept-Encoding", "gzip, deflate, br");
                        col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                        //col.Add("Pragma", "no-cache");
                        col.Add("Upgrade-Insecure-Requests", "1");

                        //req.CachePolicy = new HttpRequestCachePolicy(HttpRequestCacheLevel.NoCacheNoStore);
                        req.KeepAlive = true;
                        req.Host = "fxti.ctfx.jp";
                        req.Referer = "https://fx.ctfx.jp";

                        req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
                        req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                        req.CookieContainer = cookies;

                        string mkey = null;
                        string jspg = null;
                        string kkey = null;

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
                                doc.Load(s2);
                                mkey = doc.DocumentNode.SelectSingleNode("//input[@name='MKEY']").Attributes["value"].Value;
                                jspg = doc.DocumentNode.SelectSingleNode("//input[@name='JSPG']").Attributes["value"].Value;
                                kkey = doc.DocumentNode.SelectSingleNode("//input[@name='key']").Attributes["value"].Value;
                            }
                        }
                        if (mkey != null)
                        {

                            req = (HttpWebRequest)WebRequest.Create("https://fxti.ctfx.jp/fxdirectplus/pchart-plus/app/login.php");
                            req.Method = "POST";

                            param = "";
                            dic = new Dictionary<string, string>();
                            dic["AKEY"] = "";
                            dic["RKEY"] = "";
                            dic["MKEY"] = mkey;
                            dic["SIDX"] = "";
                            dic["JSPG"] = jspg;
                            dic["CRPG"] = "1";
                            dic["key"] = kkey;

                            foreach (string key in dic.Keys)
                                param += String.Format("{0}={1}&", key, dic[key]);

                            data = Encoding.ASCII.GetBytes(param);

                            col = req.Headers;
                            col.Add("Accept-Encoding", "gzip, deflate, br");
                            col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                            col.Add("Cache-Control", "max-age=0");
                            col.Add("Origin", "https://fxti.ctfx.jp");
                            col.Add("Upgrade-Insecure-Requests", "1");

                            req.Host = "fxti.ctfx.jp";
                            req.KeepAlive = true;
                            req.Referer = url;
                            req.ContentType = "application/x-www-form-urlencoded";
                            req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
                            req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                            req.CookieContainer = cookies;
                            req.ContentLength = data.Length;

                            using (Stream reqStream = req.GetRequestStream())
                                reqStream.Write(data, 0, data.Length);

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
                                        text += reader.ReadToEnd();
                                }
                            }
                            string sid = null;
                            CookieCollection cc = cookies.GetCookies(new Uri("https://fxti.ctfx.jp/fxdirectplus/pchart-plus/app"));
                            foreach (System.Net.Cookie cookie in cc)
                            {
                                if (cookie.Name == "pchart-plus-lid")
                                {
                                    sid = cookie.Value;
                                    log.Debug("Found pchart-plus-lid:" + cookie.Value);
                                    break;
                                }
                            }

                            if (sid != null)
                            {
                                req = (HttpWebRequest)WebRequest.Create("https://fxti.ctfx.jp/pchart-plus/app/fxti/u1121?SID=0");
                                req.Method = "POST";

                                param = "";
                                dic = new Dictionary<string, string>();
                                dic["ONETIMELOGINID"] = sid;
                                dic["SERVERVERSION"] = "1.10";
                                dic["CHANNELCD"] = "102";
                                dic["SYSTEMCD"] = "5";

                                foreach (string key in dic.Keys)
                                    param += String.Format("{0}={1}&", key, dic[key]);

                                data = Encoding.ASCII.GetBytes(param);

                                col = req.Headers;
                                col.Add("Accept-Encoding", "gzip, deflate, br");
                                col.Add("Accept-Language", "ja,en-US;q=0.9,en;q=0.8");
                                col.Add("Origin", "https://fxti.ctfx.jp");
                                col.Add("X-CTFX-Product", "pchart-plus");
                                col.Add("X-Requested-With", "XMLHttpRequest");

                                req.Host = "fxti.ctfx.jp";
                                req.KeepAlive = true;
                                req.Referer = "https://fxti.ctfx.jp/fxdirectplus/pchart-plus/app/chart.php";
                                req.ContentType = "application/x-www-form-urlencoded; charset=UTF-8";
                                req.Accept = "*/*";
                                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                                req.CookieContainer = cookies;
                                req.ContentLength = data.Length;

                                using (Stream reqStream = req.GetRequestStream())
                                    reqStream.Write(data, 0, data.Length);
                                //string text="";
                                OrderResultConstruct result = null;
                                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                                {
                                    result = GetResult(res);
                                    if (result.status == 0 && !string.IsNullOrEmpty(result.sessionid))
                                    {
                                        log.Debug("Found JSESSIONID:" + result.sessionid);
                                        //logined = true;
                                        sessionId = result.sessionid;
                                    }

                                }
                                if (string.IsNullOrEmpty(sessionId) && result != null && result.status == 30)//redirect
                                {
                                    req = (HttpWebRequest)WebRequest.Create(result.redirecturl);
                                    req.Method = "POST";

                                    col = req.Headers;
                                    col.Add("Accept-Encoding", "gzip, deflate, br");
                                    col.Add("Accept-Language", "ja,en-US;q=0.9,en;q=0.8");
                                    col.Add("Origin", "https://fxti.ctfx.jp");
                                    col.Add("X-CTFX-Product", "pchart-plus");
                                    col.Add("X-Requested-With", "XMLHttpRequest");

                                    req.Host = "fxti.ctfx.jp";
                                    req.KeepAlive = true;
                                    req.Referer = "https://fxti.ctfx.jp/fxdirectplus/pchart-plus/app/chart.php";
                                    req.ContentType = "application/x-www-form-urlencoded; charset=UTF-8";
                                    req.Accept = "*/*";
                                    req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                                    req.CookieContainer = cookies;
                                    //req.ContentLength = data.Length;

                                    //string text="";
                                    using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                                    {
                                        result = GetResult(res);
                                        if (!string.IsNullOrEmpty(result.sessionid))
                                        {
                                            log.Debug("Found JSESSIONID:" + result.sessionid);
                                            //logined = true;
                                            sessionId = result.sessionid;

                                        }
                                    }
                                }
                                if (!string.IsNullOrEmpty(sessionId))
                                {
                                    CookieContainer cookies0= new CookieContainer();
                                    CookieCollection cc0 = Helper.GetAllCookies(cookies);
                                    foreach (Cookie cookie in cc0)
                                    {
                                        if (cookie.Domain!= "fxti.ctfx.jp" || cookie.Name != "JSESSIONID")
                                        {   
                                            cookies0.Add(cookie);
                                        }
                                    }
                                    cookies0.SetCookies(new Uri("https://fxti.ctfx.jp"), "JSESSIONID=" + sessionId);
                                    cookies = cookies0;
                                }

                                LoadChartPage($"https://fxti.ctfx.jp/pchart-plus/app/fxti/r0011?SID={_SID}", null);
                                LoadChartPage($"https://fxti.ctfx.jp/pchart-plus/app/fxti/r0041?SID={_SID}", null);
                                LoadChartPage($"https://fxti.ctfx.jp/pchart-plus/app/fxti/r2241?SID={_SID}", null);
                                LoadChartPage($"https://fxti.ctfx.jp/pchart-plus/app/fxti/r0021?SID={_SID}", null);
                                LoadChartPage($"https://fxti.ctfx.jp/pchart-plus/app/fxti/r2141?SID={_SID}", null);
                                LoadChartPage($"https://fxti.ctfx.jp/pchart-plus/app/fxti/r2121?SID={_SID}", null);

                                dic = new Dictionary<string, string>();
                                dic["OUTPUTCD"] = "9";

                                LoadChartPage($"https://fxti.ctfx.jp/pchart-plus/app/fxti/r2171?SID={_SID}", dic);
                            }
                        }
                    }
                }
            }
            catch (Exception e)
            {
                log.Debug("Error:"+e.Message);
                return e.Message;
            }

            log.Debug("End");
            if (!string.IsNullOrEmpty(sessionId))
            {
                _SESN = _sesn;
                return null;
            }
            return "ERROR";
        }

        private void LoadChartPage(string url, Dictionary<string, string> dic)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "POST";

            string param = "";
            if (dic != null)
            {
                foreach (string key in dic.Keys)
                    param += String.Format("{0}={1}&", key, dic[key]);
            }
            byte[] data = Encoding.ASCII.GetBytes(param);

            WebHeaderCollection col = req.Headers;
            col.Add("Accept-Encoding", "gzip, deflate, br");
            col.Add("Accept-Language", "ja,en-US;q=0.9,en;q=0.8");
            col.Add("Origin", "https://fxti.ctfx.jp");
            col.Add("X-CTFX-Product", "pchart-plus");
            col.Add("X-Requested-With", "XMLHttpRequest");

            req.Host = "fxti.ctfx.jp";
            req.KeepAlive = true;
            req.Referer = "https://fxti.ctfx.jp/fxdirectplus/pchart-plus/app/chart.php";
            req.ContentType = "application/x-www-form-urlencoded; charset=UTF-8";
            req.Accept = "*/*";
            req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
            req.CookieContainer = cookies;
            req.ContentLength = data.Length;

            if (dic != null)
            {
                using (Stream reqStream = req.GetRequestStream())
                    reqStream.Write(data, 0, data.Length);
            }

            //string text="";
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
                    using (var reader = new StreamReader(s2, Encoding.GetEncoding("SHIFT-JIS")))
                        text += reader.ReadToEnd();
                }
            }

        }

        private HtmlAgilityPack.HtmlDocument LoadTradePage(string akey, string sesn, string url, bool top)
        {
            string re= (top)? "https://fx.ctfx.jp/smof_pcWeb/servlet/com.central_tanshifx.smof.pcweb.pcw001.servlet.PCW00102" :"https://fx.ctfx.jp/smof_pcWeb/servlet/com.central_tanshifx.smof.pcweb.pcw005.servlet.PCW00501";

            if (!top) {
                url += $"?AKEY={akey}&SID={_SID}&SESN={sesn}&TUG=1&LTC=1";
             }
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);



            WebHeaderCollection col = req.Headers;
            col.Add("Accept-Encoding", "gzip, deflate, br");
            col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
            col.Add("Cache-Control", "max-age=0");
            col.Add("Origin", "https://fx.ctfx.jp");
            col.Add("Upgrade-Insecure-Requests", "1");

            req.Host = "fx.ctfx.jp";
            req.KeepAlive = true;
            req.Referer = re;
            req.ContentType = "application/x-www-form-urlencoded";
            req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
            req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";

            req.CookieContainer = cookies;
            if (top)
            {
                req.Method = "POST";

                string param = "";
                var dic = new Dictionary<string, string>();
                dic["AKEY"] = akey;
                dic["SID"] = _SID;// "A";
                dic["SESN"] = sesn;
                dic["TUG"] = "1";
                dic["LTC"] = "1";
                if (top)
                {
                    dic["PathIFCalling"] = "/smof_pcWeb/fxti/";
                    dic["Displaysize"] = "1920 X 1080";
                }
                foreach (string key in dic.Keys)
                    param += String.Format("{0}={1}&", key, dic[key]);
                byte[] data = Encoding.ASCII.GetBytes(param);

                req.ContentLength = data.Length;

                using (Stream reqStream = req.GetRequestStream())
                    reqStream.Write(data, 0, data.Length);
            }
            else
            {
                req.Method = "GET";
                req.ContentLength = 0;
            }
            HtmlAgilityPack.HtmlDocument doc = new HtmlAgilityPack.HtmlDocument();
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
                    doc.Load(s2);
                }
            }
            return doc;

        }

        private HtmlAgilityPack.HtmlDocument LoadMainPage(string akey, string sesn, string pcw1, string pcw2, string reff)
        {
            string url = $"https://fx.ctfx.jp/smof_pcWeb/servlet/com.central_tanshifx.smof.pcweb.pcw{pcw1}.servlet.PCW{pcw2}";

            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);



            WebHeaderCollection col = req.Headers;
            col.Add("Accept-Encoding", "gzip, deflate, br");
            col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
            col.Add("Cache-Control", "max-age=0");
            col.Add("Origin", "https://fx.ctfx.jp");
            col.Add("X-Requested-With", "XMLHttpRequest");

            req.Host = "fx.ctfx.jp";
            req.KeepAlive = true;
            req.Referer = $"https://fx.ctfx.jp/smof_pcWeb/servlet/com.central_tanshifx.smof.pcweb.{reff}&SID={_SID}&SESN={sesn}&TUG=1&LTC=1";
            req.ContentType = "application/x-www-form-urlencoded";
            req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
            req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";

            req.CookieContainer = cookies;
            req.Method = "POST";

            string param = "";
            var dic = new Dictionary<string, string>();
            dic["AKEY"] = akey;
            dic["SID"] = _SID;
            dic["SESN"] = sesn;
            dic["LTC"] = "1";
            dic["FromAjax"] = "";
            foreach (string key in dic.Keys)
                param += String.Format("{0}={1}&", key, dic[key]);
            byte[] data = Encoding.ASCII.GetBytes(param);

            req.ContentLength = data.Length;

            using (Stream reqStream = req.GetRequestStream())
                reqStream.Write(data, 0, data.Length);
            HtmlAgilityPack.HtmlDocument doc = new HtmlAgilityPack.HtmlDocument();
            using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
            {
                //log.Debug("res:" + res.StatusDescription);
                Debug.WriteLine("res:" + res.StatusDescription);
                using (Stream sr = res.GetResponseStream())
                {
                    Stream s2 = sr;
                    if (res.ContentEncoding.ToLower().Contains("gzip"))
                        s2 = new GZipStream(sr, CompressionMode.Decompress);
                    else if (res.ContentEncoding.ToLower().Contains("deflate"))
                        s2 = new DeflateStream(sr, CompressionMode.Decompress);
                    doc.Load(s2);
                }
            }
            return doc;

        }
        [MethodImpl(MethodImplOptions.Synchronized)]
        private void heartbeatProc(object obj)
        {
            try
            {
                LoadMainPage("PCW00511.PCW00512", _sesn, "005", "00512", "pcw005.servlet.PCW00501?AKEY=PCW00501.PCW00511");

            }
            catch (Exception e)
            {
                log.Error("LOg off error:" + e.Message);
                //Host.SetErrorAndRestart(Name + "の接続に問題が発生したため再接続します", 3);
                Status = STATUS_DISCONNECTED;

            }
        }

        [MethodImpl(MethodImplOptions.Synchronized)]
        private void heartbeatProc2(object obj)
        {
            try
            {
                LoadMainPage("PCW00601.PCW04701", _sesn, "047", "04701", "pcw006.servlet.PCW00601?AKEY=PCW00501.PCW00601");
            }
            catch (Exception e)
            {
                log.Error("LOg off error:" + e.Message);
                //Host.SetErrorAndRestart(Name + "の接続に問題が発生したため再接続します", 3);
                Status = STATUS_DISCONNECTED;

            }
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

        private bool logoff()
        {
            log.Debug("Start");
            if (cookies != null)
            {

                try {
                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create("https://fx.ctfx.jp/mplus/mypage/mpg2020/");
                    req.Method = "GET";


                    req.ContentType = "application/x-www-form-urlencoded";
                    req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
                    req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                    req.Host = "fx.ctfx.jp";
                    req.CookieContainer = cookies;

                    using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                    {

                    }
                } catch (Exception e)
                {
                    log.Error("LOg off error:" + e.Message);
                    return false;
                }
                cookies = null;
            }

            return true;
        }
        private ErrorInfo ConvertToErrorInfo(string cd, string message)
        {
            ErrorInfo info = new ErrorInfo();
            log.Error("Error:" + cd+ "-" + message);
#if DEBUG
            Console.WriteLine("Error:" + cd + "-" + message);
#endif
            info.Message = message;
            int code = OrderResult.ERROR_OTHER;
            _errorToCode.TryGetValue(cd, out code);
            info.Code = code;
            return info;
        }
  
    }
}
