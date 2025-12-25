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
using System.IO.Compression;
using Newtonsoft.Json.Linq;

namespace PluginGaikaEx
{
    public class Main : PluginBase.CBase, PluginBase.IClient

    {
        log4net.ILog log = log4net.LogManager.GetLogger(System.Reflection.MethodBase.GetCurrentMethod().DeclaringType);

        public static Dictionary<int, string> _idToSymbol = new Dictionary<int, string>();
        public static Dictionary<string, int> _symbolToId = new Dictionary<string, int>();
        private bool demo = true;
        private Quote quote = null;
        private string _agent = "Mozilla/5.0 (Windows NT 10.0; WOW64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/102.0.0.0 Safari/537.36";
        private string _host = "mypage.gaikaex.com";
        private MT4Quote _quote = null;
        private string _coreparam="";
        public string latest_symbol;
        public decimal latest_rate = 0;
        public bool latest_busy = false;
        private bool _logsuppre = false;
        private System.Threading.Timer orderTimer;
        public Dictionary<string, int> _errorToCode = new Dictionary<string, int>()
        {
                    {"スリッページの設定値を超えた",  OrderResult.ERROR_SLIPPED},
                    {"注文可能数量を超えています",  OrderResult.ERROR_SHORTAGE},
                    {"ポジションが存在しません",  OrderResult.ERROR_NOPOSISION},
                    {"一時的に注文の受付を停止しております",  OrderResult.ERROR_CONCURRENT},
                    {"規制",  OrderResult.ERROR_REJECTED}
        };
        public Main()
        {

            if (_idToSymbol.Count == 0)
            {
                _idToSymbol.Add(1, "EURUSD");
                _idToSymbol.Add(2, "USDJPY");
                _idToSymbol.Add(3, "EURJPY");
                _idToSymbol.Add(4, "AUDJPY");
                _idToSymbol.Add(5, "GBPJPY");
                _idToSymbol.Add(6, "NZDJPY");
                _idToSymbol.Add(7, "CADJPY");
                _idToSymbol.Add(8, "CHFJPY");
                _idToSymbol.Add(9, "GBPUSD");
                _idToSymbol.Add(10, "ZARJPY");
                _idToSymbol.Add(11, "AUDUSD");
                _idToSymbol.Add(12, "NZDUSD");
                _idToSymbol.Add(13, "CNHJPY");
                _idToSymbol.Add(14, "HKDJPY");
                _idToSymbol.Add(15, "EURGBP");
                _idToSymbol.Add(16, "EURAUD");
                _idToSymbol.Add(17, "USDCHF");
                _idToSymbol.Add(18, "EURCHF");
                _idToSymbol.Add(19, "GBPCHF");
                _idToSymbol.Add(20, "AUDCHF");
                _idToSymbol.Add(21, "CADCHF");
                _idToSymbol.Add(22, "USDHKD");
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
        override
        public string Name
        {
            get
            {
                return "YJFX!外資ex";
            }
        }

        override
        public string Prefix
        {
            get
            {
                return "YJFX";
            }
        }
        override
        public int HasOption
        {
            get
            {
                return OPTION_DEMO;
            }
        }
        override
        public int QuoterId
        {
            get
            {
                return Brokers.YJFX | Brokers.OTHER;
            }
        }
        private Servers _servers = new Servers
        {
            Live = "Gaikaex-Chart1",
            Demo = "Gaikaex-Chart1"
        };

        public bool Tradable { get { return false; } }

        override
      protected string Start(List<string> symbols, string id, string password, bool dm, bool closeall, bool dmy)
        {
            log.Info("Start");
            demo = dm;
            _dummy = dmy;
            _closeall = closeall;
            string res = login(id, password);
            if (res != null)
            {
                Host.SetError(Name + "のログインに失敗しました。" + " - " + res);
                log.Error("Login Failed:" + id + "-" + password);
                return "ログインに失敗しました。";
            }

            // int type = MT4Quote.TRADE_TYPE_MARKET;// (demo) ? MT4Quote.TRADE_TYPE_MARKET : MT4Quote.TRADE_TYPE_MARKET;
            // _quote = new MT4Quote(Host, type, ID, _servers);
            // res = _quote.Start("25157649", "lF7Fya", symbols, demo, dmy);
            quote = new Quote(Host, ID, this);
            if (!quote.StartStream(symbols, cookies))
            {
                Host.SetError(Name + "レートのログインに失敗しました。" + " - " + res);
                log.Error("Login Failed:" + id + "-" + password);
                return res;
            }
            Host.AddInfoHistory(Name + "にログインしました。");
#if DEBUG
            orderTimer = new System.Threading.Timer(ordertimerProc, null, 60 * 1000,  55* 60 * 1000);
#else
            orderTimer = new System.Threading.Timer(ordertimerProc, null, 55 * 60 * 1000, 55 * 60 * 1000);
#endif
            log.Debug("End");
            return null;
        }
        override
        public void Stop()
        {
            log.Info("Start");
            if (quote != null)
            {
                quote.StopStream();
            }
            quote = null;
            logoff();
            Debug.WriteLine("Stoped");
        }

        [MethodImpl(MethodImplOptions.Synchronized)]
        public OrderResult QueryNewOrder(string symbol, int lots, int side, int type, int cross, decimal rate, decimal slip, string extra)
        {
            if (_dummy)
            {
/*#if DEBUG
                OrderResult _result = new OrderResult();
                _result.Status = OrderResult.STAUS_ERROR;
                _result.Error = new List<ErrorInfo>();
                _result.Error.Add(ConvertToErrorInfo("999 error"));
#else*/
                //_coreparam += "AMNT=" + (lots * 1000M).ToString() + "&";
                OrderResult _result = new OrderResult();
                Thread.Sleep(_rand.Next(100, 300));
                _result.Status = OrderResult.STAUS_OK;
                _result.Contracts = new List<ContractInfo>();
                ContractInfo info = new ContractInfo();
                info.Rate = rate;
                info.Lots = lots;
                _result.Contracts.Add(info);
//#endif
                return _result;
            }
            if (slip > 9)
            {
                slip = 9;
            }
            DateTime intime = DateTime.Now;
            if (!_logsuppre) log.Debug("Start");
            string param = "";
            param += "AKEY=ORDER.Common006&";
            //param += _coreparam;
            param += "_="+ GetCurrentMilli().ToString();
            string url = "https://gaikaex.net/servlet/lzca.pc.common.servlet.Common006";

            OrderPreContract result = null;
            using (HttpWebResponse res = Order2(url, param, symbol))
            {

                try
                {
                    using (res)
                    {
                        using (Stream resStream = res.GetResponseStream())
                        {
                            var serializer = new DataContractJsonSerializer(typeof(OrderPreContract));
                            result = (OrderPreContract)serializer.ReadObject(resStream);

                        }
                    }
                }
                catch (Exception e)
                {
                    log.Error("Result Serialize Error:" + e.Message);
                    Debug.WriteLine("Result Serialize Error:" + e.Message);
                }
            }
            OrderResultContract result2 = null;
            OrderResult or = new OrderResult();
            if (result != null)
            {
                if (result.common.STATUS == OrderResult.STAUS_OK)
                {
                    param = "AKEY=Ht20001.Ht20001&";
                    _coreparam = "";
                    _coreparam += "RKEY=" + HttpUtility.UrlEncode(result.data.RKEY) + "&";
                    _coreparam += "COCD=" + _symbolToId[symbol].ToString() + "&";
                    _coreparam += "SKJK=1&";
                    _coreparam += "BPRC=&";
                    _coreparam += "APRC=&";
                    _coreparam += "BSKB=" + side.ToString() + "&";
#if DEBUG
                    _coreparam += "AMNT=" + (lots * 1000M).ToString() + "&";
#else
                    _coreparam += "AMNT=" + (lots * 1000M).ToString() + "&";
#endif
                    _coreparam += "PRIC=" + rate.ToString() + "&";
                    _coreparam += "SPPG=" + slip.ToString() + "&";
                    _coreparam += "RIPT=&";
                    _coreparam += "SOPT=&";
                    param += _coreparam;
                    param += "_=" + GetCurrentMilli().ToString();
                    url =  "https://gaikaex.net/servlet/lzca.pc.cht200.servlet.CHt20001";

                    using (HttpWebResponse res = Order2(url, param, symbol))
                    {
                        try
                        {
                            using (res)
                            {
                                using (Stream resStream = res.GetResponseStream())
                                {
                                    var serializer = new DataContractJsonSerializer(typeof(OrderResultContract));
                                    result2 = (OrderResultContract)serializer.ReadObject(resStream);

                                }
                            }
                        }
                        catch (Exception e)
                        {
                            log.Error("Result Serialize Error:" + e.Message);
                            Debug.WriteLine("Result Serialize Error:" + e.Message);
                        }
                    }
                }
                else
                {
                    or.Status = OrderResult.STAUS_ERROR;
                    or.Error = new List<ErrorInfo>();
                    or.Error.Add(ConvertToErrorInfo(result.common.ERRMSG));
                    log.Debug("STATUS:"+result.common.STATUS);
                }
            }

            if (result2 != null)
            {
                or.Status = result2.common.STATUS;
                or.Date = DateTime.ParseExact(result2.common.SERVERTIME,
                                   "yyyyMMddHHmmss", CultureInfo.InvariantCulture);
                if (result2.common.STATUS == OrderResult.STAUS_OK)
                {

                    or.Contracts = new List<ContractInfo>();
                    foreach (OrderResultContract.DoneInfo sum in result2.doneInfo.DONEINFO)
                    {
                        ContractInfo con = new ContractInfo();
#if DEBUG
                        con.Lots = sum.SETTLEAMOUNT / 1000;
#else
                        con.Lots = sum.SETTLEAMOUNT / 1000;
#endif
                        con.Rate = sum.DONEPRICE;
                        or.Contracts.Add(con);
                    }

                    if (result2.data.two != null && result2.data.two.zero != null && result2.data.two.zero.positiondata != null)
                    { 
                        or.Positions = new List<PositionInfo>();
                        foreach (OrderResultContract.PositionData sum in result2.data.two.zero.positiondata)
                        {
                            PositionInfo pos = new PositionInfo();
                            pos.Side = result2.data.two.zero.BUYSELL;
                            pos.Lots = sum.UNSETTLED;
                            pos.Rate = sum.PRICE;
                            or.Positions.Add(pos);
                        }
                    }
                }
                else
                {
                    or.Status = OrderResult.STAUS_ERROR;
                    or.Error = new List<ErrorInfo>();
                    or.Error.Add(ConvertToErrorInfo(result2.common.ERRMSG));
                    log.Debug("STATUS:" + result.common.STATUS);
                }
            }

            return  or;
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
            if (_closeall)
            {
                slip = 9;
            }
            if (slip > 9)
            {
                slip = 9;
            }
            string param = "";
            param += "AKEY=ORDER.Common006&";
            //param += _coreparam;
            param += "_=" + GetCurrentMilli().ToString();
            string url =  "https://gaikaex.net/servlet/lzca.pc.common.servlet.Common006";

            OrderPreContract result = null;
            using (HttpWebResponse res = Order2(url, param, symbol)) {

                try
                {
                    using (res)
                    {
                        using (Stream resStream = res.GetResponseStream())
                        {
                            var serializer = new DataContractJsonSerializer(typeof(OrderPreContract));
                            result = (OrderPreContract)serializer.ReadObject(resStream);

                        }
                    }
                }
                catch (Exception e)
                {
                    log.Error("Result Serialize Error:" + e.Message);
                    Debug.WriteLine("Result Serialize Error:" + e.Message);
                }
            }
            OrderResultContract result2 = null;
            OrderResult or = new OrderResult();
            if (result != null)
            {
                if (result.common.STATUS == OrderResult.STAUS_OK)
                {
                    param = "AKEY=Ht20001.Ht20001&";
                    _coreparam = "";
                    _coreparam += "RKEY=" + HttpUtility.UrlEncode(result.data.RKEY) + "&";
                    _coreparam += "COCD=" + _symbolToId[symbol].ToString() + "&";
                    _coreparam += "SKJK=1&";
                    _coreparam += "BPRC=&";
                    _coreparam += "APRC=&";
                    _coreparam += "BSKB=" + ((side == BUY) ? "1":"0") + "&";
#if DEBUG
                    _coreparam += "AMNT=" + (lots * 1000M).ToString() + "&";
#else
                    _coreparam += "AMNT=" + (lots * 1000M).ToString() + "&";
#endif
                    _coreparam += "PRIC=" + ((side == BUY) ? bidrate.ToString() : askrate.ToString()) + "&";
                    _coreparam += "SPPG=" + slip.ToString() + "&";
                    _coreparam += "RIPT=&";
                    _coreparam += "SOPT=&";
                    param += _coreparam;
                    param += "_=" + GetCurrentMilli().ToString();
                    url =  "https://gaikaex.net/servlet/lzca.pc.cht200.servlet.CHt20001";

                    using (HttpWebResponse res = Order2(url, param, symbol))
                    {
                        try
                        {
                            using (res)
                            {
                                using (Stream resStream = res.GetResponseStream())
                                {
                                    var serializer = new DataContractJsonSerializer(typeof(OrderResultContract));
                                    result2 = (OrderResultContract)serializer.ReadObject(resStream);

                                }
                            }
                        }
                        catch (Exception e)
                        {
                            log.Error("Result Serialize Error:" + e.Message);
                            Debug.WriteLine("Result Serialize Error:" + e.Message);
                        }
                    }
                }
                else
                {
                    or.Status = OrderResult.STAUS_ERROR;
                    or.Error = new List<ErrorInfo>();
                    or.Error.Add(ConvertToErrorInfo(result.common.ERRMSG));
                    log.Debug("STATUS:" + result.common.STATUS);
                }
            }
            if (result2 != null)
            {
                or.Status = result2.common.STATUS;
                or.Date = DateTime.ParseExact(result2.common.SERVERTIME,
                                   "yyyyMMddHHmmss", CultureInfo.InvariantCulture);
                if (result2.common.STATUS == OrderResult.STAUS_OK)
                {

                    or.Contracts = new List<ContractInfo>();
                    foreach (OrderResultContract.DoneInfo sum in result2.doneInfo.DONEINFO)
                    {
                        ContractInfo con = new ContractInfo();
#if DEBUG
                        con.Lots = sum.SETTLEAMOUNT / 1000;
#else
                        con.Lots = sum.SETTLEAMOUNT / 1000;
#endif
                        con.Rate = sum.DONEPRICE;
                        or.Contracts.Add(con);
                    }

                    if (result2.data.two != null && result2.data.two.zero != null && result2.data.two.zero.positiondata != null)
                    {
                        or.Positions = new List<PositionInfo>();
                        foreach (OrderResultContract.PositionData sum in result2.data.two.zero.positiondata)
                        {
                            PositionInfo pos = new PositionInfo();
                            pos.Side = result2.data.two.zero.BUYSELL;
                            pos.Lots = sum.UNSETTLED;
                            pos.Rate = sum.PRICE;
                            or.Positions.Add(pos);
                        }
                    }
                }
                else
                {
                    or.Status = OrderResult.STAUS_ERROR;
                    or.Error = new List<ErrorInfo>();
                    or.Error.Add(ConvertToErrorInfo(result2.common.ERRMSG));
                    log.Debug("STATUS:" + result.common.STATUS);
                }
            }
            return or;
        }


        public HttpWebResponse Order2(string url, string dic, string symbol)
        {
            if (!_logsuppre) log.Debug("Start");

            ServicePointManager.ServerCertificateValidationCallback =
            new RemoteCertificateValidationCallback(OnRemoteCertificateValidationCallback);
            url += "?" + dic;
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "GET";

            //req.ContentType = "application/x-www-form-urlencoded";
            req.Accept = "application/json, text/javascript, */*; q=0.01";

            WebHeaderCollection col = req.Headers;
            col.Add("Accept-Encoding", "gzip, deflate, br");
            col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
            col.Add("Pragma", "no-cache");
            col.Add("X-Requested-With", "XMLHttpRequest");

            req.CachePolicy = new HttpRequestCachePolicy(HttpRequestCacheLevel.NoCacheNoStore);
            req.KeepAlive = true;
            req.Host = (demo) ? "d.gaikaex.net" : "gaikaex.net";
            req.Referer = (demo) ? "https://d.gaikaex.net/servlet/Login" : "https://gaikaex.net/servlet/lzca.pc.cht200.servlet.CHt20011?P004=1&conNum=1";
            req.UserAgent = _agent;

            //CookieCollection cc = cookies.GetCookies(new Uri((demo) ? "https://d.gaikaex.net" : "https://gaikaex.net"));

            // cc.Add(new System.Net.Cookie("test", "ans"));
            req.CookieContainer = cookies;// new CookieContainer();// cookies;
            //req.CookieContainer.Add(cc);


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
                //HttpWebRequest req = (HttpWebRequest)WebRequest.Create("https://mypage.gaikaex.com/servlet/login");
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create("https://fx.gaikaex.com/servlet/login");
                req.Method = "GET";

                req.ContentType = "application/x-www-form-urlencoded";
                req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/avif,image/webp,image/apng,*/*;q=0.8,application/signed-exchange;v=b3;q=0.9";
                req.UserAgent = _agent;
                WebHeaderCollection col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                req.Host = _host;
                req.CookieContainer = cookies;
                HttpWebResponse res = (HttpWebResponse)req.GetResponse();

                log.Debug("res:" + res.StatusDescription);

                //req = (HttpWebRequest)WebRequest.Create("https://mypage.gaikaex.com/servlet/lzca.pc.cot001.servlet.COt00102");
                req = (HttpWebRequest)WebRequest.Create("https://fx.gaikaex.com/servlet/lzca.pc.cot001.servlet.COt00102");
                req.Method = "POST";

                string param = "";
                var dic = new Dictionary<string, string>();
                dic["actionMethod"] = "doLogin";
                dic["P001"] = id;
                dic["P002"] = pass;
                dic["AKEY"] = "Ot00101.Ot00102";

                foreach (string key in dic.Keys)
                    param += String.Format("{0}={1}&", key, dic[key]);

                byte[] data = Encoding.ASCII.GetBytes(param);


                req.ContentType = "application/x-www-form-urlencoded";
                req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
                req.UserAgent = _agent;
                col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                //col.Add("Origin", "https://mypage.gaikaex.com");
                col.Add("Origin", "https://fx.gaikaex.com");
                col.Add("Upgrade-Insecure-Requests", "1");
                req.KeepAlive = true;
                req.Host =  _host;
                //req.Referer = "https://mypage.gaikaex.com/servlet/login";
                req.Referer = "https://fx.gaikaex.com/servlet/login";
                req.CookieContainer = cookies;
                req.ContentLength = data.Length;

                using (Stream reqStream = req.GetRequestStream())
                    reqStream.Write(data, 0, data.Length);

                using (res = (HttpWebResponse)req.GetResponse())
                {
                    log.Debug("res:" + res.StatusDescription);

                }

                string redirectUrl = res.ResponseUri.ToString();


                //req = (HttpWebRequest)WebRequest.Create("https://mypage.gaikaex.com/servlet/lzca.pc.common.servlet.Common201?AKEY=Ot00102.Common201&SESN=&_=" + DateTime.Now);
                req = (HttpWebRequest)WebRequest.Create("https://fx.gaikaex.com/servlet/lzca.pc.common.servlet.Common201?AKEY=Ot00102.Common201&SESN=&_=" + DateTime.Now);
                req.Method = "GET";

                req.Accept = "application/json, text/javascript, */*; q=0.01";
                req.UserAgent = _agent;
                col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                col.Add("X-Requested-With", "XMLHttpRequest");
                req.KeepAlive = true;
                req.Host = _host;
                //req.Referer = "https://mypage.gaikaex.com/servlet/lzca.pc.cot001.servlet.COt00102";
                req.Referer = redirectUrl;
                req.CookieContainer = cookies;
                JToken items = null;
                string text = "";
                JObject body = null;
                using ( res = (HttpWebResponse)req.GetResponse())
                {
                    using (Stream resStream = res.GetResponseStream())
                    {
                        Stream s2 = resStream;
                        if (res.ContentEncoding.ToLower().Contains("gzip"))
                            s2 = new GZipStream(s2, CompressionMode.Decompress);
                        else if (res.ContentEncoding.ToLower().Contains("deflate"))
                            s2 = new DeflateStream(s2, CompressionMode.Decompress);
                        using (var reader = new StreamReader(s2, Encoding.GetEncoding("UTF-8")))
                        {

                            HtmlAgilityPack.HtmlDocument doc = new HtmlAgilityPack.HtmlDocument();
                            text = reader.ReadToEnd();
                            doc.LoadHtml(text);
                            //doc.Load(s2);
                            body = JObject.Parse(doc.DocumentNode.InnerText);
                            items = body.SelectToken("data");
                        }

                    }
                }
                if(items == null)
                {
                    if (body != null)
                    {
                        return body.SelectToken("common").SelectToken("ERRMSG").ToString();
                    }
                    return text;
                }

                req = (HttpWebRequest)WebRequest.Create("https://gaikaex.net/servlet/exlogin");
                req.Method = "POST";

                param = "";
                dic.Clear();
                dic["AKEY"] = "Ot00101.Ot00102";
                dic["RKEY"] = items.SelectToken("RKEY").ToString();
                dic["SESSIONID"] = items.SelectToken("SESSIONID").ToString();
                dic["ACUSTOMERNO"] = items.SelectToken("ACUSTOMERNO").ToString();
                dic["SSODIV"] = items.SelectToken("SSODIV").ToString();
                dic["ASEX"] = items.SelectToken("ASEX").ToString();
                dic["ANOTICEDIV"] = items.SelectToken("ANOTICEDIV").ToString();
                dic["CPROMULGATION_DATE"] = items.SelectToken("CPROMULGATION_DATE").ToString();

                foreach (string key in dic.Keys)
                    param += String.Format("{0}={1}&", key, dic[key]);

                data = Encoding.ASCII.GetBytes(param);

                req.ContentType = "application/x-www-form-urlencoded";
                req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
                req.UserAgent = _agent;
                col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                col.Add("Origin", "https://mypage.gaikaex.com");
                col.Add("Upgrade-Insecure-Requests", "1");
                req.Host = "gaikaex.net";
                req.KeepAlive = true;
                //req.Referer = "https://mypage.gaikaex.com/servlet/lzca.pc.cot001.servlet.COt00102";
                req.Referer = "https://fx.gaikaex.com/servlet/lzca.pc.cot001.servlet.COt00102";
                req.CookieContainer = cookies;
                req.ContentLength = data.Length;

                using (Stream reqStream = req.GetRequestStream())
                    reqStream.Write(data, 0, data.Length);

                using (res = (HttpWebResponse)req.GetResponse())
                {
                    log.Debug("res:" + res.StatusDescription);

                    string url = "https://gaikaex.net";

                    CookieCollection cc2 = cookies.GetCookies(new Uri(url));
                    foreach (System.Net.Cookie cookie in cc2)
                    {
                        string cn = "zpkaccydmio_v2";
                        if (cookie.Name == cn)
                        {
                            logined = true;
                            log.Debug("Found zpkaccydmio_v2:" + cookie.Value);

                            break;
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
            return (logined) ? null : "";
        }
        private void ordertimerProc(object obj)
        {
            if (latest_rate != 0)
            {
                latest_busy = true;
                decimal rate = latest_rate;
                _logsuppre = true;
                OrderResult res = QueryNewOrder(latest_symbol, 0, SELL, CBase.MARKET, 0, rate, 0, null);
                _logsuppre = false;
                //log.Info("dummy order:"+latest_symbol+"-"+rate);
                latest_busy = false;
            }
        }

        private bool logoff()
        {
            log.Debug("Start");
            if (cookies != null)
            {

                try                                                     
                {
                    //HttpWebRequest req = (HttpWebRequest)WebRequest.Create("https://mypage.gaikaex.com/servlet/logout?LOGOUT=0");
                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create("https://fx.gaikaex.com/servlet/logout?LOGOUT=0");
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
        protected ErrorInfo ConvertToErrorInfo(string message)
        {
            if (!_logsuppre) log.Info("ConvertToError:" + message);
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
        /* private static long GetCurrentMilli()
         {
             DateTime Jan1970 = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);
             TimeSpan javaSpan = DateTime.UtcNow - Jan1970;
             return (long)javaSpan.TotalMilliseconds;
         }*/


    }


}
