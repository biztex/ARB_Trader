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
using System.IO.Compression;
using HtmlAgilityPack;

namespace PluginRAKUTEN
{
    class OrderResultConstruct
    {
        public int lots { get; set; }
        public decimal contractprice { get; set; }
    }

    public class Main : PluginBase.CBase, PluginBase.IClient

    {
        log4net.ILog log = log4net.LogManager.GetLogger(System.Reflection.MethodBase.GetCurrentMethod().DeclaringType);

        public  Dictionary<int, string> _idToSymbol = new Dictionary<int, string>();
        public  Dictionary<string, int> _symbolToId = new Dictionary<string, int>();
        private bool mt4 = true;
        private Quote quote = null;
        //public Dictionary<int, int> _lots = new Dictionary<int, int>();
        //public Dictionary<int, int> _sides = new Dictionary<int, int>();
        private System.Threading.Timer heartbeatTimer;
        private string pageHash;
        private string flashId;
        private string flashHash;
        private string flashTime;
        private string customerNo;
        private System.Random rand;
        private decimal contrate;
        //private long lastorder=0;

        //private string heatbeat;

        public Dictionary<string, int> _errorToCode = new Dictionary<string, int>()
        {
            {"9999",  OrderResult.ERROR_OVERTIME},
            {"2",  OrderResult.ERROR_SLIPPED},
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
            ConcurrentTime = 3000;
            RejectedWaitTime = 1000;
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
                return "楽天証券FX";
            }
        }
        override

        public string Prefix
        {
            get
            {
                return "RKTN";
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
                return Brokers.RKTN | Brokers.OTHER;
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
            //_lots.Clear();
            //_sides.Clear();
            _dummy = dmy;
            mt4 = dm;
            _closeall = closeall;
            quote = new Quote(Host, ID,this);

            if (mt4)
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
                return res;
            }
            Host.AddInfoHistory(Name + "にログインしました。");
            log.Debug("End");

            if (!mt4)
            {
                quote.StartStream(symbols, cookies, flashId, flashHash, flashTime, customerNo);
            }
            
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
                if (mt4)
                {
                    quote.Stop();
                }
                else
                {
                    quote.StopStream();
                }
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
            string url;
            if (type == MARKET)
            {
                param += "tkt=" + sid.ToString() + "&";
                param += "thn=" + (lots * RateBase).ToString() + "&";
                param += "bbt=" + (side + 1).ToString() + "&";
                param += "gnp=" + rate.ToString() + "&";
                param += "slp=" + slip.ToString() + "&";
                param += "cnld=0&";
                param += "cnl=1&";
                url = (mt4) ? "https://fx.rakuten-sec.co.jp/api/APIASStreamingOrder" : "https://fx.rakuten-sec.co.jp/api/APIASStreamingOrder";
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
                param += "token=" + pageHash + "&";
                param += "status=COMPLETE&";
                param += "pageHash=" + pageHash + " & ";
                url = (mt4) ? "https://fx.rakuten-sec.co.jp/web/order/open/leave.action" : "https://fx.rakuten-sec.co.jp/web/order/open/leave.action";
            }
            List<string> result = new List<string>();

            using (HttpWebResponse res = Order2(url, param, symbol))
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
                        using (var reader = new StreamReader(s2, Encoding.GetEncoding("UTF-8")))
                        {
                            while (!reader.EndOfStream)
                            {
                                string line = reader.ReadLine();
                                result.Add(line);
                                log.Info("result:" + line);
                            }

                        }
                    }

                    /*using (Stream resStream = res.GetResponseStream())
                    using (StreamReader reader = new StreamReader(resStream, Encoding.GetEncoding("UTF-8")))
                    {
                        while (!reader.EndOfStream)
                        {
                            string line = reader.ReadLine();
                            result.Add(line);
                            log.Info("result:" + line);
                        }
                    }*/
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
                    string line1 = result[0];
                    string[] items = line1.Split('\t');
                    or = new OrderResult();
                    or.Status = int.Parse(items[0]);
                    if (or.Status == OrderResult.STAUS_OK)
                    {
                        string s = items[2].Trim();
                        or.Date = DateTime.ParseExact(items[2],
                                           "yyyyMMddHHmmssfff", CultureInfo.InvariantCulture);

                        if(result.Count > 1)
                        {
                            string line2 = result[1];
                            string[] items2 = line2.Split('\t');
                            if(int.Parse(items2[0]) == 1) {


                                or.Contracts = new List<ContractInfo>();
                                ContractInfo con = new ContractInfo();
                                con.Lots = lots;
                                //_lots.Add(sid, con.Lots);
                                //_sides.Add(sid, side);
                                //MatchCollection r = Regex.Matches(items2[1], @".*レート：([0-9\.]*)");
                                try
                                {
                                    //Match m = r[1];
                                    //con.Rate = decimal.Parse(m.Value);// decimal.Parse(items2[1].Substring(items2[1].IndexOf(":")+1));
                                    string rt = items2[1].Substring(items2[1].IndexOf("レート：") + 4);
                                    rt = rt.Substring(0, rt.IndexOf("で"));
                                    con.Rate =contrate= decimal.Parse(rt);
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
                                or.Error.Add(ConvertToErrorInfo("2 " + items2[1]));
                                log.Info($"order error1:{line1} - count:{result.Count}");
                                //log.Info($"order error2:{line2}");
                                if (result.Count > 2)
                                {
                                    line2 = result[2];
                                    log.Info($"order error:{line2} - count:{result.Count}");
                                }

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
                            con.Rate =rate;
                            or.Contracts.Add(con);
                            //_lots.Add(sid, con.Lots);
                            //_sides.Add(sid, side);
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
            Console.WriteLine($"slp:{slip} - {slip.ToString()}");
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
            //int lot = 0;
            //_lots.TryGetValue(id, out lot);
            //int side = 0;
            //_sides.TryGetValue(id, out side);
            string url = "";
            string param = "";
            if (_closeall ||  slip ==99)
            {
                param += "tka.tkt=" + _symbolToId[symbol].ToString() + "&";
                param += "cnld=0&";
                param += "cnl=1&";

                url = (mt4) ? "https://fx.rakuten-sec.co.jp/api/APIAllSettleOrder" : "https://fx.rakuten-sec.co.jp/api/APIAllSettleOrder";
            }
            else
            {
                //_lots.Remove(id);
                param += "tkt=" + _symbolToId[symbol].ToString() + "&";
                param += "thn=" + (lots * RateBase).ToString() + "&";
                if (side == SELL)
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
                url = (mt4) ? "https://fx.rakuten-sec.co.jp/api/APIASStreamingOrder" : "https://fx.rakuten-sec.co.jp/api/APIASStreamingOrder";

            }
            List<string> result = new List<string>();

            using (HttpWebResponse res = Order2(url, param, symbol))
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
                        using (var reader = new StreamReader(s2, Encoding.GetEncoding("UTF-8")))
                        {
                            while (!reader.EndOfStream)
                            {
                                string line = reader.ReadLine();
                                result.Add(line);
                                log.Info("result:" + line);
                            }

                        }
                    }
/*                    using (Stream resStream = res.GetResponseStream())
                    using (var reader = new StreamReader(resStream, Encoding.GetEncoding("UTF-8")))
                    {
                        while (!reader.EndOfStream)
                        {
                            string line = reader.ReadLine();
                            result.Add(line);
                            log.Info("result:" + line);
                            log.Info("param:" + param);
                        }
                    }*/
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
                    string line1 = result[0];
                    string[] items = line1.Split('\t');
                    or = new OrderResult();
                    or.Status = int.Parse(items[0]);
                    if (or.Status == OrderResult.STAUS_OK)
                    {
                        or.Date = DateTime.ParseExact(items[2],
                                           "yyyyMMddHHmmssfff", CultureInfo.InvariantCulture);
                        //_lots.Remove(id);
                        //_sides.Remove(id);

                        if (result.Count > 1)
                        {
                            string line2 = result[1];
                            string[] items2 = line2.Split('\t');
                            if (items2.Length > 3)
                            {
                                if (int.Parse(items2[0]) == 1)
                                {


                                    or.Contracts = new List<ContractInfo>();
                                    ContractInfo con = new ContractInfo();
                                    con.Lots = lots;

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
                                        con.Rate = (side == SELL) ? askrate : bidrate;
                                        log.Error("Result rate Error:" + e.Message);
                                    }
                                    or.Contracts.Add(con);
                                }
                                else
                                {
                                    or.Status = OrderResult.STAUS_ERROR;
                                    or.Error = new List<ErrorInfo>();
                                    or.Error.Add(ConvertToErrorInfo("2 " + items2[1]));
                                    log.Info($"order error1:{line1} - count:{result.Count}");
                                    log.Info($"order error2:{line2}");
                                    if (result.Count > 2)
                                    {
                                        line2 = result[2];
                                        log.Info($"order error:{line2} - count:{result.Count}");
                                    }

                                }
                            }
                            else
                            {

                                or.Contracts = new List<ContractInfo>();
                                ContractInfo con = new ContractInfo();
                                con.Lots = lots;

                                try
                                {
                                    decimal rt = decimal.Parse(items2[1]);
                                    string cnt = symbol.Substring(symbol.Length - 3, 3);
                                    int digit10 = (int)Math.Pow(10, ((cnt == "JPY") ? 2 : 4));
                                    if (side == BUY)
                                    {
                                        con.Rate = contrate + rt/digit10;
                                    }
                                    else
                                    {
                                        con.Rate = contrate - rt/digit10;
                                    }
                                }
                                catch (Exception e)
                                {
                                    con.Rate = (side == SELL) ? askrate : bidrate;
                                    log.Error("Result rate Error:" + e.Message);
                                }
                                or.Contracts.Add(con);

                            }

                        }
                        else
                        {
                            or.Contracts = new List<ContractInfo>();
                            ContractInfo con = new ContractInfo();
                            OrderResultConstruct result2 = GetResult();
                            if(result2!=null)
                            {
                                con.Lots = result2.lots;
                                con.Rate = result2.contractprice;
                            }
                            else
                            {
                                con.Lots = lots;
                                con.Rate = (side == SELL) ? askrate : bidrate;
                                log.Error("no result");
                            }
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
                    //_lots.Remove(id);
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
            col.Add("Origin", (mt4) ? "https://fx.rakuten-sec.co.jp" : "https://fx.rakuten-sec.co.jp");

            req.CachePolicy = new HttpRequestCachePolicy(HttpRequestCacheLevel.NoCacheNoStore);
            req.KeepAlive = true;
            req.Host = (mt4) ? "fx.rakuten-sec.co.jp" : "fx.rakuten-sec.co.jp";
            req.Referer = (mt4) ? "https://fx.rakuten-sec.co.jp/web/PIATT/RunSpeed0.html?1.2" : "https://fx.rakuten-sec.co.jp/web/PIATT/RunSpeed0.html?1.2";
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
#endif
        private OrderResultConstruct GetResult()
        {
            OrderResultConstruct result = null;// new OrderResultConstruct();
            try
            {
                int count = 10;
                while (count-- > 0)
                {
                    string date = DateTime.Now.ToString("yyyy/MM/dd");

                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create("https://fx.rakuten-sec.co.jp/web/inquiry/execution.action");
                    req.Method = "POST";

                    string param = "";
                    param += "pageHash=" + pageHash + "&";

                    byte[] data = Encoding.ASCII.GetBytes(param);

                    req.ContentType = "application/x-www-form-urlencoded";
                    req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,image/apng,*/*;q=0.8";
                    req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                    WebHeaderCollection col = req.Headers;
                    col.Add("Accept-Encoding", "gzip, deflate, br");
                    col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                    col.Add("Upgrade-Insecure-Requests", "1");
                    col.Add("Cache-Control", "max-age=0");
                    col.Add("Origin", "https://fx.rakuten-sec.co.jp");
                    req.Host = "fx.rakuten-sec.co.jp";
                    req.Referer = "https://fx.rakuten-sec.co.jp/web/top.action";
                    req.KeepAlive = true;
                    req.CookieContainer = cookies;
                    req.ContentLength = data.Length;


                    using (Stream reqStream = req.GetRequestStream())
                    {
                        reqStream.Write(data, 0, data.Length);
                    }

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
                            doc.Load(s2, Encoding.GetEncoding("UTF-8"));
                            result = new OrderResultConstruct();
                            HtmlNode node = doc.DocumentNode.SelectSingleNode("//div[@id='executionTables']");


                            HtmlNodeCollection trs = node.SelectNodes("//tr[@class='']");
                            HtmlNode tr = trs.First<HtmlNode>();//
                            HtmlNodeCollection tds = tr.ChildNodes;
                            List<string> tdvs = new List<string>();
                            foreach (HtmlNode n in tds)
                            {
                                if (n.Name == "td")
                                {
                                    tdvs.Add(n.InnerText);
                                }
                            }
                            string status = tdvs[2];
                            if (status != "決済")
                            {
                                Thread.Sleep(1000);
                                continue;
                            }

                            result = new OrderResultConstruct();
                            result.lots = int.Parse(tdvs[4].Replace(",",""))/ RateBase;
                            result.contractprice = decimal.Parse(tdvs[5]);
                            break;
                        }
                    }
                }
            }
            catch (Exception e)
            {
                log.Error(e.Message);
                result = null;
            }
            log.Debug("End");
            return result;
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
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create((mt4) ? "https://www.rakuten-sec.co.jp/web/fx/login.html" : "https://www.rakuten-sec.co.jp/web/fx/login.html");
                req.Method = "GET";
                req.ContentType = "application/x-www-form-urlencoded";
                req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                WebHeaderCollection col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                col.Add("Upgrade-Insecure-Requests", "1");
                req.Host = (mt4) ? "www.rakuten-sec.co.jp" : "www.rakuten-sec.co.jp";
                req.Referer = (mt4) ? "https://www.rakuten-sec.co.jp/web/fx/?l-id=product-nav_fx" : "https://www.rakuten-sec.co.jp/web/fx/?l-id=product-nav_fx";
                req.CookieContainer = cookies;
                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                {
                    log.Debug("res:" + res.StatusDescription);
                }

                //login 
                req = (HttpWebRequest)WebRequest.Create((mt4) ? "https://fx.rakuten-sec.co.jp/web/webMainLogin.action" : "https://fx.rakuten-sec.co.jp/web/webMainLogin.action");
                req.Method = "POST";

                string param = "";
                var dic = new Dictionary<string, string>();
                dic["loginId"] = id;
                dic["password"] = pass;
                dic["x"] = rand.Next(2, 148).ToString();
                dic["y"] = rand.Next(2, 30).ToString();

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
                req.Host = (mt4) ? "fx.rakuten-sec.co.jp" : "fx.rakuten-sec.co.jp";
                req.Referer = (mt4) ? "https://www.rakuten-sec.co.jp/web/fx/login.html" : "https://www.rakuten-sec.co.jp/web/fx/login.html";
                req.CookieContainer = cookies;
                req.ContentLength = data.Length;

                using (Stream reqStream = req.GetRequestStream())
                    reqStream.Write(data, 0, data.Length);

                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                {
                    log.Debug("res:" + res.StatusDescription);
                }

                //get pageHash
                req = (HttpWebRequest)WebRequest.Create((mt4) ? "https://fx.rakuten-sec.co.jp/web/top.action" : "https://fx.rakuten-sec.co.jp/web/top.action");
                req.Method = "GET";
                req.ContentType = "application/x-www-form-urlencoded";
                req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                col.Add("Upgrade-Insecure-Requests", "1");
                req.Host = (mt4) ? "fx.rakuten-sec.co.jp" : "fx.rakuten-sec.co.jp";
                req.Referer = (mt4) ? "https://www.rakuten-sec.co.jp/web/fx/login.html" : "https://www.rakuten-sec.co.jp/web/fx/login.html";
                req.CookieContainer = cookies;
                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                {
                    using (Stream sr = res.GetResponseStream())
                    {
                        HtmlAgilityPack.HtmlDocument doc = new HtmlAgilityPack.HtmlDocument();
                        doc.Load(sr);

                        pageHash = doc.DocumentNode.SelectSingleNode("//input[@id='pageHash']").Attributes["value"].Value;
                        flashId = doc.DocumentNode.SelectSingleNode("//input[@id='flashWindowId']").Attributes["value"].Value;
                        flashHash = doc.DocumentNode.SelectSingleNode("//input[@id='flashHash']").Attributes["value"].Value;
                        flashTime = doc.DocumentNode.SelectSingleNode("//input[@id='flashHashTime']").Attributes["value"].Value;
                        customerNo = doc.DocumentNode.SelectSingleNode("//input[@id='customerNo']").Attributes["value"].Value;

                    }


                }

                //data request
                req = (HttpWebRequest)WebRequest.Create((mt4) ? "https://fx.rakuten-sec.co.jp/web/get-speed-sso-key" : "https://fx.rakuten-sec.co.jp/web/get-speed-sso-key");
                req.Method = "POST";
                req.Accept = "*/*";
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";

                col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                req.Host = "fx.rakuten-sec.co.jp";
                req.Referer = "https://fx.rakuten-sec.co.jp/web/PIATT/RunRateBoard.html?1495018382293";
                req.CookieContainer = cookies;
                req.ContentLength = 0;

                string ssokey = "";
                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                {

                    string text = "";
                    using (Stream resStream = res.GetResponseStream())
                    using (var reader = new StreamReader(resStream, Encoding.GetEncoding("UTF-8")))
                        text += reader.ReadToEnd();
                    string s = text.Replace("\"", "");
                    s = s.Replace("}", "");
                    ssokey = s.Substring(s.IndexOf("ssoKey:") + 7);
                    /*MatchCollection rg = Regex.Matches(s, ".*ssoKey:([0-9A-Z]*)");
                    try
                    {
                        Match m = rg[1];
                        ssokey = m.Value;
                    }
                    catch (Exception e)
                    {
                        Debug.WriteLine("Result matcth Error:" + e.Message);
                    } */

                }

                req = (HttpWebRequest)WebRequest.Create("https://fx.rakuten-sec.co.jp/api/APIAuthenticateSSOKey?ssokey=" + ssokey);
                req.Method = "GET";
                req.ContentType = "application/x-www-form-urlencoded";
                req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";

                col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                col.Add("Upgrade-Insecure-Requests", "1");
                req.Host = "fx.rakuten-sec.co.jp";
                req.Referer = "https://fx.rakuten-sec.co.jp/web/PIATT/RunRateBoard.html?1495018382293";
                req.CookieContainer = cookies;

                string guid = Guid.NewGuid().ToString().ToUpper();
                guid = guid.Replace("{", "");
                guid = guid.Replace("}", "");

                cookies.Add(new Uri("https://fx.rakuten-sec.co.jp/"), new System.Net.Cookie("FXWSESSION", guid));

                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                {
                    log.Debug("res:" + res.StatusDescription);

                    string text = "";
                    using (Stream resStream = res.GetResponseStream())
                    using (var reader = new StreamReader(resStream, Encoding.GetEncoding("Shift_JIS")))
                        text += reader.ReadToEnd() + "\r\n";

                    string url = (mt4) ? "https://fx.rakuten-sec.co.jp/web/" : "https://fx.rakuten-sec.co.jp/web/";

                    CookieCollection cc2 = cookies.GetCookies(new Uri(url));
                    foreach (System.Net.Cookie cookie in cc2)
                    {
                        string cn = (mt4) ? "JSESSIONID" : "JSESSIONID";
                        if (cookie.Name == cn)
                        {
                            logined = true;
                            log.Debug("Found JSESSIONID:" + cookie.Value);

                            break;
                        }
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
                heartbeatTimer = new System.Threading.Timer(heartbeatProc, null, 0, 10000);
                return null;
            }
            return  "ERROR";



        }
        [MethodImpl(MethodImplOptions.Synchronized)]
        private void heartbeatProc(object obj)
        {
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create((mt4) ? "https://fx.rakuten-sec.co.jp/api/APIGetASSpeedData?tkt=1" : "https://fx.rakuten-sec.co.jp/api/APIGetASSpeedData?tkt=1");
                req.Method = "GET";

                req.ContentType = "application/x-www-form-urlencoded"; 
                 req.Accept = "text/plain,*/*;q=0.8";
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                WebHeaderCollection col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                col.Add("Upgrade-Insecure-Requests", "1");
                req.Host = "fx.rakuten-sec.co.jp" ;
                req.Referer = (mt4) ? "https://fx.rakuten-sec.co.jp/web/PIATT/RunSpeed0.html?1.2" : "https://fx.rakuten-sec.co.jp/web/PIATT/RunSpeed0.html?1.2";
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
                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create((mt4) ? "https://fx.rakuten-sec.co.jp/web/logout.action" : "https://fx.rakuten-sec.co.jp/web/logout.action");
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
            _errorToCode.TryGetValue(items[0], out code);
            info.Code = code;
            info.Message = items[1];
            return info;
        }
 

    }
}
