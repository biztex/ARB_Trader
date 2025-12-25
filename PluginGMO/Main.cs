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

namespace PluginGMO
{
       public class Main : PluginBase.CBase, PluginBase.IClient
    {
        log4net.ILog log = log4net.LogManager.GetLogger(System.Reflection.MethodBase.GetCurrentMethod().DeclaringType);

        public static Dictionary<int, string> _idToSymbol = new Dictionary<int, string>();
        public static Dictionary<string, int> _symbolToId = new Dictionary<string, int>();

        private string jsessionid = null;
        private System.Threading.Timer heartbeatTimer;
        private System.Threading.Timer orderTimer;

        public string latest_symbol;
        public decimal latest_rate=0;
        public bool latest_busy = false;
        private string restarterror;
#pragma warning disable CS0414 // フィールド 'Main.testcount' が割り当てられていますが、値は使用されていません
        private int testcount = 0;//for test
#pragma warning restore CS0414 // フィールド 'Main.testcount' が割り当てられていますが、値は使用されていません
        private int heatbeatcount;
        private long heatbeattime;
#pragma warning disable CS0108 // 'Main._rand' は継承されたメンバー 'CBase._rand' を非表示にします。非表示にする場合は、キーワード new を使用してください。
        private System.Random _rand = new System.Random();
#pragma warning restore CS0108 // 'Main._rand' は継承されたメンバー 'CBase._rand' を非表示にします。非表示にする場合は、キーワード new を使用してください。
        public string agent = "Mozilla/5.0 (Windows NT 10.0; WOW64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/87.0.4280.88 Safari/537.36";


        public Dictionary<string, int> _errorToCode = new Dictionary<string, int>()
        {
            {"FXTH0003",  OrderResult.ERROR_SLIPPED},
            {"FXTH0123",  OrderResult.ERROR_SHORTAGE},
            {"FXTH0129",  OrderResult.ERROR_OVERMAX},
            {"FXTH0130",  OrderResult.ERROR_SHORTAGE},
            {"FXTH0148",  OrderResult.ERROR_ORDERFIX},
            {"FXTH0104",  OrderResult.ERROR_REJECTED},
            {"FXCV0113", OrderResult.ERROR_DISCONNECTED}

        };


#pragma warning disable CS0108 // 'Main._demo' は継承されたメンバー 'CBase._demo' を非表示にします。非表示にする場合は、キーワード new を使用してください。
        private bool _demo = true;
#pragma warning restore CS0108 // 'Main._demo' は継承されたメンバー 'CBase._demo' を非表示にします。非表示にする場合は、キーワード new を使用してください。
        private Quote quote = null;

        private bool _logsuppre = false;

        public Main()
         {
            if (_idToSymbol.Count == 0)
            {

                _idToSymbol.Add(21, "USDJPY");
                _idToSymbol.Add(22, "EURJPY");
                _idToSymbol.Add(23, "GBPJPY");
                _idToSymbol.Add(24, "AUDJPY");
                _idToSymbol.Add(25, "NZDJPY");
                _idToSymbol.Add(26, "CADJPY");
                _idToSymbol.Add(27, "CHFJPY");
                _idToSymbol.Add(29, "ZARJPY");
                _idToSymbol.Add(31, "EURUSD");
                _idToSymbol.Add(32, "GBPUSD");
                _idToSymbol.Add(33, "AUDUSD");
                _idToSymbol.Add(34, "NZDUSD");
                _idToSymbol.Add(35, "EURGBP");
                _idToSymbol.Add(36, "EURAUD");
                _idToSymbol.Add(37, "GBPAUD");
                _idToSymbol.Add(39, "EURCHF");
                _idToSymbol.Add(40, "GBPCHF");
                _idToSymbol.Add(41, "USDCHF");
            }
            if (_symbolToId.Count == 0)
            {
                foreach (KeyValuePair<int, string> kv in _idToSymbol)
                {
                    _symbolToId.Add(kv.Value, kv.Key);
                }
            }


        }
        override

       public string Name
        {
            get
            {
#if VIRTUAL
                return "GMOクリック証券(バーチャル)";
#else
                return "GMOクリック証券";
#endif
            }
        }
        override

        public string Prefix {
            get
            {
                return "GMO";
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
                return Brokers.GMO | Brokers.OTHER;
            }
        }
        public bool Tradable { get { return false; } }

        override
        protected string Start(List<string> symbols, string id, string password, bool dm, bool closeall, bool dmy)
        {
            log.Info("Start");
#if DEMO
            _demo = true;
#else
            _demo = dm;
#endif
            _dummy = dmy;
            heatbeatcount = 0;
            _closeall = closeall;
            restarterror = null;
            string res = login(id, password);
            if (res!= null)
            {
                Host.SetError( Name + "のログインに失敗しました。" + " - " +res);
                log.Error("Login Failed:" + id + "-" + password);
                return res;    
            }
            quote = new Quote(Host, jsessionid, ID, this);
            quote._idToSymbol2.Clear();
            foreach (string symbol in symbols)
            {
                log.Info("symbol:" + symbol);
                string s = symbol.Replace("/", "");
                quote._idToSymbol2.Add(_symbolToId[s], s);
            }
            heartbeatTimer = new System.Threading.Timer(heartbeatProc, null, 0, 30000);
            orderTimer = new System.Threading.Timer(ordertimerProc, null, 55*60 * 1000, 55*60 * 1000);
            Host.AddInfoHistory(Name + "にログインしました。");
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

        [MethodImpl(MethodImplOptions.Synchronized)]
        public OrderResult QueryNewOrder(string symbol, int lots, int side, int type, int cross, decimal rate, decimal slip, string extra)
        {
            if (!_logsuppre) log.Debug("Start");
            DateTime intime = DateTime.Now;
#if VIRTUAL
            OrderResult or = new OrderResult();
            Thread.Sleep(_rand.Next(100, 300));
            or.Status = OrderResult.STAUS_OK;
            or.Contracts = new List<ContractInfo>();
            ContractInfo info = new ContractInfo();
            info.Rate = rate;
            info.Lots = lots;
            or.Contracts.Add(info);
#else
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
            string url=null;
            if (!_logsuppre) log.Debug("type" + type);
            if (type == CBase.MARKET)
            {
                param += "tkt=" + _symbolToId[symbol].ToString() + "&";
                param += "kst=1&";//Position Type
                param += "thn=" + lots.ToString() + "&";
                param += "bbt=" + side.ToString() + "&";
                param += "bnd=1&";//成行
                param += "gnp=" + rate.ToString() + "&";
                param += "pno=" + extra + "&";//Price sequence
                param += "mdt=" + cross.ToString() + "&";//両建て
                param += "slp=" + slip.ToString() + "&";

                url = (_demo) ? "https://fx-demo.click-sec.com/neo/rfl/speedChumon" : "https://fx.click-sec.com/neo/rfl/speedChumon";
                Debug.WriteLine(string.Format("in2={0},out2={1}", intime.Ticks, DateTime.Now.Ticks));
                log.Debug(url);
                log.Debug(param);
                log.Debug(symbol);
            }
            else
            {
                param += "tkt=" + _symbolToId[symbol].ToString() + "&";
                param += "bbt=" + side.ToString() + "&";
                param += "crp=" + rate.ToString() + "&";
                param += "sjt=1&";
                param += "thn=" + lots.ToString() + "&";
                param += "dat=2&";//無期限
                param += "bnd=1&";
                param += "rqn=" + GetCurrentMilli().ToString() + "&";
                url = (_demo) ? "https://fx-demo.click-sec.com/neo/rfl/tsujoChumon" : "https://fx.click-sec.com/neo/rfl/tsujoChumon";

            }
            OrderResultConstruct result = null;
            OrderResult or = null;
            using (HttpWebResponse res = Order2(url, param, symbol))
            {
                if (res != null)
                {
                    using (res)
                    {
                        using (Stream resStream = res.GetResponseStream())
                        {
                            using (Stream resStream2 = new MemoryStream())
                            {
                                int retry = 0;
                                while (retry++ < 3) { 
                                    try
                                    {
                                        resStream.CopyTo(resStream2);
                                        resStream2.Position = 0;
                                        var serializer = new DataContractJsonSerializer(typeof(OrderResultConstruct));
                                        result = (OrderResultConstruct)serializer.ReadObject(resStream2);
                                        break;
                                    }
                                    catch (Exception e)
                                    {
                                        resStream2.Position = 0;
                                        string text = "";
                                        using (var reader = new StreamReader(resStream2, Encoding.GetEncoding("UTF-8")))
                                            text += reader.ReadToEnd();

                                        log.Error(e.Message);
                                        log.Error("Result Serialize Error:" + text);
                                        Debug.WriteLine("Result Serialize Error:" + text);
                                        Thread.Sleep(100);
                                    }
                                }
                            }
                        }
                    }
                }else if (restarterror!=null)
                {
                    or = new OrderResult();
                    or.Status = OrderResult.STAUS_ERROR;
                    or.Error = new List<ErrorInfo>();
                    ErrorInfo ei = new ErrorInfo();
                    ei.Code = OrderResult.ERROR_DISCONNECTED;
                    ei.Message =restarterror;
                    or.Error.Add(ei);
                    // Host.SetErrorAndRestart(Name + "の接続が切れましたので再接続します", 60);
                    Status = STATUS_DISCONNECTED;

                    return or;
                }
            }
            if (result != null)
            {
                or = new OrderResult();
                or.Status = result.responseStatus;
                or.Date = DateTime.ParseExact(result.responseDatetime,
                                   "yyyyMMddHHmmss", CultureInfo.InvariantCulture);
                if (result.responseStatus == OrderResult.STAUS_OK)
                {
                    if (type == CBase.MARKET)
                    {
                        or.Contracts = new List<ContractInfo>();
                        ContractInfo con = new ContractInfo();
                        if (result.nariyukiChumonResponse != null)
                        {
                            con.Lots = PluginBase.Helper.ToInt( result.nariyukiChumonResponse.yakujoSuryo);
                            con.Rate =PluginBase.Helper.ToDecimal(result.nariyukiChumonResponse.yakujoRate);
                            or.Contracts.Add(con);
                        }
                        if(con.Lots == 0)
                        foreach (OrderResultConstruct.NkcResponse nkc in result.nariyukiKessaiChumonResponse)
                        {
                            con.Lots = PluginBase.Helper.ToInt(nkc.yakujoSuryo);
                            con.Rate = PluginBase.Helper.ToDecimal(nkc.yakujoRate);
                            or.Contracts.Add(con);
                        }

                        or.Positions = new List<PositionInfo>();
                        foreach (OrderResultConstruct.TgSummary sum in result.tategyokuSummary)
                        {
                            PositionInfo pos = new PositionInfo();
                            pos.Side = PluginBase.Helper.ToInt(sum.baibai);
                            pos.Lots = PluginBase.Helper.ToInt(sum.tategyokuSuryo);
                            pos.Rate = PluginBase.Helper.ToDecimal(sum.tategyokuRate);
                            or.Positions.Add(pos);
                        }
                    }
                    /*else
                    {
                        or.Contracts = new List<ContractInfo>();
                        if (result.chumonBango != null)
                        {
                            ContractInfo con = new ContractInfo();
                            con.Lots = lots;
                            con.Rate = rate;
                            or.Contracts.Add(con);
                            or.OrderNum = result.chumonBango;
                        }


                    } */
                }
                else
                {
                    or.Status = OrderResult.STAUS_ERROR;
                    or.Error = new List<ErrorInfo>();
                    foreach (OrderResultConstruct.Error er in result.errorMessage)
                    {
                        ErrorInfo ei = ConvertToErrorInfo(er.errorMessageText);
                        or.Error.Add(ei);
                        if(ei.Code == OrderResult.ERROR_DISCONNECTED)
                        {
                            ConvertToErrorInfo(er.errorMessageText);
                            Status = STATUS_DISCONNECTED;
//                            Host.SetErrorAndRestart(Name + "の接続が切れましたので再接続します", 30);
                        }

                    }
                    log.Debug(url + param + symbol);
                    if (!_logsuppre) log.Error(param);
                }
            }
#endif
            if (!_logsuppre) log.Debug("End");
            return or;
        }

        [MethodImpl(MethodImplOptions.Synchronized)]
        public OrderResult QueryCancelLimitOrder(string ordernum)
        {

            string param = "";
            param += "cmk=" + ordernum + "&";
            param += "rqn=" + GetCurrentMilli().ToString() + "&";
            string url = (_demo) ? "https://fx-demo.click-sec.com/neo/rfl/chumonTorikeshi" : "https://fx.click-sec.com/neo/rfl/chumonTorikeshi";
            OrderResultConstruct result = null;
            using (HttpWebResponse res = Order2(url, param, null))
            {

                using (Stream resStream = res.GetResponseStream())
                {
                    var serializer = new DataContractJsonSerializer(typeof(OrderResultConstruct));
                    result = (OrderResultConstruct)serializer.ReadObject(resStream);

                }
            }
            OrderResult or = new OrderResult();
            or.Status = result.responseStatus;
            or.Date = DateTime.ParseExact(result.responseDatetime,
                               "yyyyMMddHHmmss", CultureInfo.InvariantCulture);
            if (result.responseStatus == OrderResult.STAUS_OK)
            {
                or.Status = OrderResult.STAUS_ERROR;
                or.Error = new List<ErrorInfo>();
                ErrorInfo info = new ErrorInfo();
                info.Code = 0;
                info.Message = "指値注文は約定しませんでした。";
                or.Error.Add(info);
            }
            else
            {
                OrderResultConstruct.Error er = result.errorMessage[0];
                ErrorInfo info = ConvertToErrorInfo(er.errorMessageText);
                if(info.Code == OrderResult.ERROR_ORDERFIX)
                {
                    or.Status = OrderResult.STAUS_OK;
                    or.OrderNum = null;
                }
                else
                {
                    or.Status = OrderResult.STAUS_ERROR;
                    or.Error = new List<ErrorInfo>();
                    or.Error.Add(info);
                }
            }
            return or;

        }

        [MethodImpl(MethodImplOptions.Synchronized)]
        public OrderResult QueryAllCloseOrder(string symbol, int lots, int side,  decimal bidrate, decimal askrate, decimal slip, string extra)
        {
            log.Debug("Start");
#if VIRTUAL
            OrderResult or = new OrderResult();
            Thread.Sleep(_rand.Next(100, 300));
            or.Status = OrderResult.STAUS_OK;
            or.Contracts = new List<ContractInfo>();
            ContractInfo info = new ContractInfo();
            info.Rate = (side == BUY) ? bidrate : askrate;
            info.Lots = lots;
            or.Contracts.Add(info);
            log.Debug("End");
            return or;
#else
            /*OrderResult _result2 = new OrderResult();
            _result2.Status = OrderResult.STAUS_ERROR;
            _result2.Error = new List<ErrorInfo>();

            _result2.Error.Add(ConvertToErrorInfo("9999]error"));
            Host.SetErrorAndRestart(Name + "の接続に問題が発生しましたので再接続します", 15);
            return _result2;*/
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
            string param = "";
            OrderResultConstruct result = null;
            if (_closeall || slip == 99)
            {
                param += "tkt=" + _symbolToId[symbol].ToString() + "&";
                param += "kst=1&";//Position Type
                param += "bnd=1&";//成行
                if (askrate != 0)
                {
                    param += "gna=" + askrate.ToString() + "&";
                }
                if (bidrate != 0)
                {
                    param += "gnb=" + bidrate.ToString() + "&";
                }
                param += "pno=" + extra + "&";//Price sequence
                param += "slp=" + slip.ToString() + "&";

                string url = (_demo) ? "https://fx-demo.click-sec.com/neo/rfl/speedChumonZenKessai" : "https://fx.click-sec.com/neo/rfl/speedChumonZenKessai";
                string text = "";
                using (HttpWebResponse res = Order2(url, param, symbol))
                {
                    log.Info("get stream");
                    if (res != null)
                    {
                        using (res)
                        {
                            using (Stream resStream = res.GetResponseStream())
                            {
                                using (var reader = new StreamReader(resStream, Encoding.GetEncoding("UTF-8")))
                                    text += reader.ReadToEnd();
                                MemoryStream ms = new MemoryStream(Encoding.UTF8.GetBytes(text));
                                try
                                {
                                    var serializer = new DataContractJsonSerializer(typeof(OrderResultConstruct));
                                    result = serializer.ReadObject(ms) as OrderResultConstruct;
                                }
                                catch (Exception e)
                                {
                                    log.Error(e.Message);
                                    log.Error("Result Serialize Error:" + text);
                                    Debug.WriteLine("Result Serialize Error:" + text);
                                    Thread.Sleep(100);
                                }
                            }
                        }
                    }
                    else if (restarterror != null)
                    {
                        OrderResult or = new OrderResult();
                        or = new OrderResult();
                        or.Status = OrderResult.STAUS_ERROR;
                        or.Error = new List<ErrorInfo>();
                        ErrorInfo ei = new ErrorInfo();
                        ei.Code = OrderResult.ERROR_DISCONNECTED;
                        ei.Message = restarterror;
                        or.Error.Add(ei);
                        Status = STATUS_DISCONNECTED;
                        //Host.SetErrorAndRestart(Name + "の接続が切れましたので再接続しますため再接続します", 60);
                        return or;
                    }
                }
            }
            else
            {
                string url = null;
                param += "tkt=" + _symbolToId[symbol].ToString() + "&";
                param += "kst=1&";//Position Type
                param += "thn=" + lots.ToString() + "&";
                param += "bbt=" + ((side==BUY)? "1":"0")+ "&";
                param += "bnd=1&";//成行
                param += "gnp=" + ((side== BUY)? bidrate.ToString():askrate.ToString()) + "&";
                param += "pno=" + extra + "&";//Price sequence
                param += "mdt=0&";//両建て
                param += "slp=" + slip.ToString() + "&";

                url = (_demo) ? "https://fx-demo.click-sec.com/neo/rfl/speedChumon" : "https://fx.click-sec.com/neo/rfl/speedChumon";
                OrderResult or = null;
/*//////////
                or = new OrderResult();
                or.Status = OrderResult.STAUS_ERROR;
                or.Error = new List<ErrorInfo>();
                int code = OrderResult.ERROR_OVERTIME;
                or.Error.Add(new ErrorInfo(OrderResult.ERROR_OVERTIME, "約定情報を取得できませんでした。"));
                return or;
//////*/ 
                using (HttpWebResponse res = Order2(url, param, symbol))
                {
                    if (res != null)
                    {
                        using (res)
                        {
                            using (Stream resStream = res.GetResponseStream())
                            {
                                using (Stream resStream2 = new MemoryStream())
                                {
                                    int retry = 0;
                                    while (retry++ < 3)
                                    {
                                        try
                                        {
                                            resStream.CopyTo(resStream2);
                                            resStream2.Position = 0;
                                            var serializer = new DataContractJsonSerializer(typeof(OrderResultConstruct));
                                            result = (OrderResultConstruct)serializer.ReadObject(resStream2);
                                            break;
                                        }
                                        catch (Exception e)
                                        {
                                            resStream2.Position = 0;
                                            string text = "";
                                            using (var reader = new StreamReader(resStream2, Encoding.GetEncoding("UTF-8")))
                                                text += reader.ReadToEnd();

                                            log.Error(e.Message);
                                            log.Error("Result Serialize Error:" + text);
                                            Debug.WriteLine("Result Serialize Error:" + text);
                                            Thread.Sleep(100);
                                        }
                                    }
                                }
                            }
                        }
                    }
                    else if (restarterror != null)
                    {
                        or = new OrderResult();
                        or.Status = OrderResult.STAUS_ERROR;
                        or.Error = new List<ErrorInfo>();
                        ErrorInfo ei = new ErrorInfo();
                        ei.Code = OrderResult.ERROR_DISCONNECTED;
                        ei.Message = restarterror;
                        or.Error.Add(ei);
                        Status = STATUS_DISCONNECTED;

                        //Host.SetErrorAndRestart(Name + "の接続が切れましたので再接続します", 60);
                        return or;
                    }
                }

            }

            if (result != null)
            {
                OrderResult or = new OrderResult();
                or.Status = result.responseStatus;
                or.Date = DateTime.ParseExact(result.responseDatetime,
                                   "yyyyMMddHHmmss", CultureInfo.InvariantCulture);
                if (result.responseStatus == 0)
                {
                    log.Info("status ok");
                    or.Status = OrderResult.STAUS_OK;
                    or.Contracts = new List<ContractInfo>();
                    ContractInfo con = new ContractInfo();
                    foreach (OrderResultConstruct.NkcResponse nkc in result.nariyukiKessaiChumonResponse)
                    {
                        con.Lots = PluginBase.Helper.ToInt(nkc.yakujoSuryo);
                        con.Rate = PluginBase.Helper.ToDecimal(nkc.yakujoRate);
                        if (con.Lots > 0 && con.Rate > 0)
                        {
                            break;
                        }
                        log.Error("result is zero:lots=" + con.Lots+",rate="+con.Rate);
                        //or.Contracts.Add(con);
                    }
                    if ((con.Lots==0 || con.Rate==0))
                    {
                        if (result.nariyukiChumonResponse != null)
                        {
                            int l = PluginBase.Helper.ToInt(result.nariyukiChumonResponse.yakujoSuryo);
                            decimal r = PluginBase.Helper.ToDecimal(result.nariyukiChumonResponse.yakujoRate);
                            log.Info($"take nariyukiChumonResponse:con.Lost={con.Lots},con.Rate={con.Rate},l={l},r={r}");
                            if (l > 0)
                            {
                                con.Lots = l;
                            }
                            if (r > 0)
                            {
                                con.Rate = r;
                            }
                        }
                        else
                        {
                            log.Info("no position error");
                            or.Status = OrderResult.STAUS_ERROR;
                            or.Error = new List<ErrorInfo>();
                            ErrorInfo info = new ErrorInfo();
                            info.Code = OrderResult.ERROR_NOPOSISION;
                            info.Message = "決済対象のポジションが存在しませんでした。";
                            or.Error.Add(info);
                            log.Debug("End");
                            return or;

                        }
                        //or.Contracts.Add(con);
                    }
                    or.Contracts.Add(con);

                    or.Positions = new List<PositionInfo>();
                    foreach (OrderResultConstruct.TgSummary sum in result.tategyokuSummary)
                    {
                        PositionInfo pos = new PositionInfo();
                        pos.Side = PluginBase.Helper.ToInt(sum.baibai);
                        pos.Lots = PluginBase.Helper.ToInt(sum.tategyokuSuryo);
                        pos.Rate = PluginBase.Helper.ToDecimal(sum.tategyokuRate);
                        or.Positions.Add(pos);
                    }
                }
                else
                {
                    log.Info("status error");
                    or.Status = OrderResult.STAUS_ERROR;
                    or.Error = new List<ErrorInfo>();
                    foreach (OrderResultConstruct.Error er in result.errorMessage)
                    {
                        ErrorInfo ei = ConvertToErrorInfo(er.errorMessageText);
                        or.Error.Add(ei);
                        if (ei.Code == OrderResult.ERROR_DISCONNECTED)
                        {
                            ConvertToErrorInfo(er.errorMessageText);
                            Status = STATUS_DISCONNECTED;
                            //Host.SetErrorAndRestart(Name + "の接続が切れましたので再接続しますため再接続します", 60);
                        }

                    }
                }
                log.Debug("End");
                return or;
            }
            log.Error("error end");
            return null;
#endif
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

                req.ContentType = "application/x-www-form-urlencoded";
                req.Accept = "application/json, text/javascript, */*; q=0.01";

                WebHeaderCollection col =  req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                col.Add("Pragma", "no-cache");
                col.Add("X-Requested-With", "XMLHttpRequest");

                req.CachePolicy = new HttpRequestCachePolicy(HttpRequestCacheLevel.NoCacheNoStore);
                req.KeepAlive = true;
                req.Host = (_demo) ? "fx-demo.click-sec.com" : "fx.click-sec.com";
                req.Referer = (_demo) ? "https://fx-demo.click-sec.com/neo/web/speed-order.html?" : "https://fx.click-sec.com/neo/web/speed-order.html?" + _symbolToId[symbol].ToString();
                req.UserAgent = agent;// "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                req.ContentLength = data.Length;

                CookieCollection cc = cookies.GetCookies(new Uri((_demo) ? "https://fx-demo.click-sec.com/neo" : "https://fx.click-sec.com/neo"));

                req.CookieContainer = new CookieContainer();// cookies;
                req.CookieContainer.Add(cc);

                using (Stream reqStream = req.GetRequestStream())
                {
                    reqStream.Write(data, 0, data.Length);
                }

                res = (HttpWebResponse)req.GetResponse();
            }catch(Exception e)
            {
                log.Error(e.Message);
                if (e.Message.IndexOf("502") >= 0)
                {
                    res = null;
                    restarterror = e.Message;
                }
            }
            if (!_logsuppre) log.Debug("End");
            return res;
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
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create((_demo) ? "https://fx-demo.click-sec.com/neo/demo-sso/sso-redirect" : "https://sec-sso.click-sec.com/loginweb/tool-redirect");
                req.Method = "POST";

                string param = "";
                var dic = new Dictionary<string, string>();
                dic["j_username"] = id;
                dic["j_password"] = pass;
                dic["LoginForm"] = "login";
                dic["s"] = "09";
                dic["p"] = "06";
                //dic["sp"] = "";
                //dic["rp"] = "";

                foreach (string key in dic.Keys)
                    param += String.Format("{0}={1}&", key, dic[key]);

                byte[] data = Encoding.ASCII.GetBytes(param);


                //req.Host = (_demo) ? "fx-demo.click-sec.com" : "sec-sso.click-sec.com";
                req.ContentType = "application/x-www-form-urlencoded";
                req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
                req.UserAgent = agent;// "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                req.CookieContainer = cookies;
                req.ContentLength = data.Length;

                using (Stream reqStream = req.GetRequestStream())
                    reqStream.Write(data, 0, data.Length);

                string url = null;
                string location = null;
                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                {
                    log.Debug("res:" + res.StatusDescription);

                    if (!_demo)
                    {
                        location = res.Headers.Get("location");
                        if (string.IsNullOrEmpty(location))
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
                            }
                            if (text != "")
                            {
                                string mes=null;
                                if (text.IndexOf("認証に失敗") > 0)
                                {
                                    mes=" ユーザーID、またはパスワードが違います。";
                                }
                                else if (text.IndexOf("規定回数") > 0)
                                {
                                    mes="パスワードロック中です。認証の失敗が規定回数を超えたためパスワードがロックされました。";
                                }
                                else if (text.IndexOf("メンテナンス") > 0)
                                {
                                    mes="只今メンテナンスを行っております。";
                                }
                                if (mes != null)
                                {
                                    return mes;
                                }

                            }
                            return null;
                        }
                    }
                    else
                    {
                        url = res.ResponseUri.ToString();
                        if (url != null && url.Contains("/mypage"))
                        {
                            url = url.Substring(0, url.IndexOf("/mypage"));

                            CookieCollection cc = cookies.GetCookies(new Uri(url));
                            foreach (Cookie cookie in cc)
                            {
                                if (cookie.Name == "JSESSIONID")
                                {
                                    jsessionid = cookie.Value;
                                    log.Debug("Found JSESSIONID:" + jsessionid);
                                    break;
                                }
                            }
                        }

                    }
                }
                if (!_demo)
                {
                    
                    req = (HttpWebRequest)WebRequest.Create(location);
                    req.Method = "PUT";

                    WebHeaderCollection col = req.Headers;
                    col.Add("Accept-Encoding", "gzip, deflate, br");
                    col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                    col.Add("Pragma", "no-cache");
                    col.Add("X-Requested-With", "XMLHttpRequest");

                    req.CachePolicy = new HttpRequestCachePolicy(HttpRequestCacheLevel.NoCacheNoStore);
                    req.KeepAlive = true;
                    req.Host = (_demo) ? "fx-demo.click-sec.com" : "sec-sso.click-sec.com";
                    req.Referer = "https://kabu.click-sec.com/sec1-c/mypage/top.do";

                    req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
                    req.UserAgent = agent;// "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                    req.CookieContainer = cookies;


                    using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                    {
                        location = res.Headers.Get("location");
                        if (string.IsNullOrEmpty(location))
                        {
                            log.Info("location2 is empty");
                            return "location2 is empty";
                        }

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

                }

                url = (_demo) ? "https://fx-demo.click-sec.com/neo" : "https://fx.click-sec.com/neo";

                CookieCollection cc2 = cookies.GetCookies(new Uri(url));
                foreach (Cookie cookie in cc2)
                {
                    if (cookie.Name == "JSESSIONID")
                    {
                        if (_demo)
                        {
                            logined = true;
                        }
                        log.Debug("Found JSESSIONID:" + cookie.Value);

                        break;
                    }
                }
                if (_demo)
                {

                }



            }
            catch (Exception e)
            {
                log.Debug("Error:"+e.Message);
                return e.Message;
            }

            log.Debug("End");
            return (logined)?null:"ERROR";
        }
        [MethodImpl(MethodImplOptions.Synchronized)]
        private void heartbeatProc(object obj)
        {
            try
            {
                if (heatbeatcount == 0)
                {
                    heatbeattime = CBase.GetCurrentMilli();
                }
                heatbeatcount++;
                if (heatbeatcount > 4)
                {
                    heatbeatcount = 0;
                }

                HttpWebRequest req = (HttpWebRequest)WebRequest.Create((_demo)? "https://fx-demo.click-sec.com/neo/rfl/eventNotify" : "https://fx.click-sec.com/neo/rfl/eventNotify");
                req.Method = "POST";

                string param = "";
                var dic = new Dictionary<string, string>();
                dic["after"] = heatbeattime.ToString();

                foreach (string key in dic.Keys)
                    param += String.Format("{0}={1}&", key, dic[key]);

                byte[] data = Encoding.ASCII.GetBytes(param);
                req.ContentType = "application/x-www-form-urlencoded; charset=UTF-8";
                req.Accept = "application/json, text/javascript, */*; q=0.01";
                req.UserAgent = agent;// "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                WebHeaderCollection col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                col.Add("X-Requested-With", "XMLHttpRequest");
                col.Add("Origin", (_demo)? "https://fx-demo.click-sec.com" : "https://fx.click-sec.com");
                req.Host = (_demo) ? "fx-demo.click-sec.com" : "fx.click-sec.com";
                req.Referer = (_demo) ? "https://fx-demo.click-sec.com/neo/web/trade" : "https://fx.click-sec.com/neo/web/trade";
                req.CookieContainer = cookies;
                req.ContentLength = data.Length;

                using (Stream reqStream = req.GetRequestStream())
                    reqStream.Write(data, 0, data.Length);
#if DEBUG
                string text = "";
#endif
                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                {
#if DEBUG
                    using (Stream resStream = res.GetResponseStream())
                    using (var reader = new StreamReader(resStream, Encoding.GetEncoding("UTF-8")))
                    {
                        text = reader.ReadToEnd();
                        //Console.WriteLine("Heartbeat:" + text);
                    } 
#endif
                }
            }
            catch (Exception e)
            {
                //log.Error("LOg off error:" + e.Message);
                Status = STATUS_DISCONNECTED;


                //Host.SetErrorAndRestart(Name + "の接続に問題が発生したため再接続します", 30);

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
                _logsuppre = true;
                OrderResult res =  QueryNewOrder(latest_symbol, 1, SELL, CBase.LIMIT, 0, rate, 0, null);
                _logsuppre =false;
                //log.Info("dummy order:"+latest_symbol+"-"+rate);
                latest_busy = false;
            }
        }

        private bool logoff()
        {
            log.Debug("Start");
            if (cookies != null)
            {

                try {
                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create((_demo) ? "https://fx-demo.click-sec.com/neo/demo-sso/sso-logout" : "https://sec-sso.click-sec.com/loginweb/sso-logout");
                    req.Method = "GET";


                    req.ContentType = "application/x-www-form-urlencoded";
                    req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,image/webp,*/*;q=0.8";
                    req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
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
        private ErrorInfo ConvertToErrorInfo(string message)
        {
            ErrorInfo info = new ErrorInfo();
            string[] items = message.Split(new[] { '[', ']' });
            if(!_logsuppre) log.Error("Error:" + items[1] + "-" + items[0]);
#if DEBUG
            Console.WriteLine("Error:" + items[1] + "-" + items[0]);
#endif
            info.Message = items[0];
            int code = OrderResult.ERROR_OTHER;
            _errorToCode.TryGetValue(items[1], out code);
            info.Code = code;
            return info;
        }
  
    }
}
