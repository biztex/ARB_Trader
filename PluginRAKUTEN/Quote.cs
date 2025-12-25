using PluginBase;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading.Tasks;
//using DdeNet.Client;
using System.Diagnostics;
using NDde.Client;
using System.Threading;
using System.Net;
using System.Net.Cache;
using System.IO.Pipes;
using System.Runtime.InteropServices;

namespace PluginRAKUTEN
{
    [StructLayout(LayoutKind.Sequential, Pack = 4)]
    struct MqlTick
    {
        //ushort dummy;
        public long time;         // 最新の価格更新の時間 
        public double bid;           // 現在のBid価格 
        public double ask;           // 現在のAsk価格 
        public double last;         // 最後の取引の現在価格(Last) 
        public ulong volume;       // 現在のLast価格の数量 
        public long time_msc;     // ミリ秒単位の最新の価格更新の時間 
        public ushort flags;         // ティックフラグ 
    };
    public class Quote
    {
        log4net.ILog log = log4net.LogManager.GetLogger(System.Reflection.MethodBase.GetCurrentMethod().DeclaringType);


        private static List<IHost> _hosts = new List<IHost>();

        private static DdeClient client = null;
        private IHost _host;
        private int _brokerid;
        private bool stop;
        private Main _main;
        private long _start;

        public Quote(IHost h, int id, Main m)
        {
            _host = h;
            _brokerid = id;
            _main = m;
            stop = false;
        }

        public bool Start(List<string> symbols)
        {
            _hosts.Add(this._host);
            if (client != null)
            {
                return true;
            }
            try
            {
                if (CBase._MT4isDDE) {
                    client = new DdeClient("MT4", "QUOTE");
                    client.Connect();

                    client.Advise += OnAdvise;
                    client.Disconnected += OnDisconnected;
                    foreach (string symbol in symbols)
                    {
                        client.StartAdvise(symbol.Replace("/", ""), 1, true, 60000);
                    }
                } else {
                    using (NamedPipeClientStream stream = new NamedPipeClientStream("RK-CONTROL"))
                    {
                        stream.Connect();
                        //byte[] data = System.Text.Encoding.ASCII.GetBytes("close.");
                        //stream.Write(data, 0, data.Length);
                        //stream.Flush();
                        Thread.Sleep(1500);
                        foreach (string symbol in symbols)
                        {
                            string sbl = symbol.Replace("/", "");
                            byte[] data = System.Text.Encoding.ASCII.GetBytes(sbl);
                            stream.Write(data, 0, data.Length);
                            Thread.Sleep(1500);
                        }
                    }
                    log.Info("host count:" + _hosts.Count);
                    if (_hosts.Count == 1)
                    {
                        Thread.Sleep(3000);
                        foreach (string symbol in symbols)
                        {
                            StartMT4Stream(symbol.Replace("/", ""));
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                client = null;
                Debug.WriteLine(ex.ToString());
                log.Error("MT4 connect:" + ex.Message);
                return false;
            }
            return true;
        }

        private void OnAdvise(object sender, DdeAdviseEventArgs args)
        {
            string[] item = args.Text.TrimEnd().Split(' ');
            string symbol = args.Item.ToString();
            decimal bid = Decimal.Parse(item[2]);
            decimal ask = Decimal.Parse(item[3]);
            //foreach (IHost ht in _hosts)
            /*Parallel.ForEach<IHost>(_hosts, ht =>
            {
                Task.Run(() =>
                {
                    ht.UpdateRates(_brokerid, symbol, bid, ask, null);
                });
            });*/
            if (!stop)
            {
                switch (symbol)
                {
                    case "USDJPY":
                        if (bid != 0)
                        {
                            bid += 0.001M;
                        }
                        if (ask != 0)
                        {
                            ask -= 0.001M;
                        }
                        break;
                    case "EURJPY":
                        if (bid != 0)
                        {
                            bid += 0.003M;
                        }
                        if (ask != 0)
                        {
                            ask -= 0.003M;
                        }
                        break;
                    case "EURUSD":
                        if (bid != 0)
                        {
                            bid += 0.00001M;
                        }
                        if (ask != 0)
                        {
                            ask -= 0.00001M;
                        }
                        break;
                    case "GBPJPY":
                        if (bid != 0)
                        {
                            bid += 0.005M;
                        }
                        if (ask != 0)
                        {
                            ask -= 0.005M;
                        }
                        break;
                    case "GBPUSD":
                        if (bid != 0)
                        {
                            bid += 0.00001M;
                        }
                        if (ask != 0)
                        {
                            ask -= 0.00001M;
                        }
                        break;
                    case "AUDJPY":
                        if (bid != 0)
                        {
                            bid += 0.003M;
                        }
                        if (ask != 0)
                        {
                            ask -= 0.003M;
                        }
                        break;
                    case "AUDUSD":
                        if (bid != 0)
                        {
                            bid += 0.00003M;
                        }
                        if (ask != 0)
                        {
                            ask -= 0.00003M;
                        }
                        break;

                }
            }
            foreach (IHost ht in _hosts)
            {
                Task.Run(() =>
                {
                    ht.UpdateRates(_brokerid, symbol, bid, ask, null);
                });
            }

            //Console.WriteLine("end advise");
        }

        private void OnDisconnected(object sender, DdeDisconnectedEventArgs args)
        {

        }

        public void Stop()
        {
            log.Debug("Start");
            foreach (IHost ht in _hosts)
            {
                if (ht == _host)
                {
                    _hosts.Remove(ht);
                    break;
                }
            }
            if (_hosts.Count == 0 && client != null)
            {
                client.Disconnect();
                client = null;
            }
            if (!CBase._MT4isDDE)
            {
                log.Info("host count:" + _hosts.Count);
                if (_hosts.Count == 0)
                {
                    StopMT4Stream();
                }
            }
            log.Debug("End");
        }

        private void StartMT4Stream(string symbol)
        {
            log.Info("Start");
            Task.Run(() =>
            {
                using (NamedPipeClientStream stream = new NamedPipeClientStream("RK-" + symbol))
                {
                    // サーバに接続
                    stream.Connect();
                    log.Info("stream connected");
                    // メッセージを送信（書き込み）
                    MqlTick mgl = new MqlTick();
                    int size = Marshal.SizeOf(mgl);
                    byte[] buf = new byte[size];
                    while (!stop)
                    {
                        stream.Read(buf, 0, size);
                        unsafe
                        {
                            fixed (byte* pbuf = buf)
                            {
                                mgl = *(MqlTick*)pbuf;
                                decimal bid = (decimal)mgl.bid;
                                decimal ask = (decimal)mgl.ask;
                                if (!stop)
                                {
                                    switch (symbol)
                                    {
                                        case "USDJPY":
                                            if (bid != 0)
                                            {
                                                bid += 0.001M;
                                            }
                                            if (ask != 0)
                                            {
                                                ask -= 0.001M;
                                            }
                                            break;
                                        case "EURJPY":
                                            if (bid != 0)
                                            {
                                                bid += 0.003M;
                                            }
                                            if (ask != 0)
                                            {
                                                ask -= 0.003M;
                                            }
                                            break;
                                        case "EURUSD":
                                            if (bid != 0)
                                            {
                                                bid += 0.00001M;
                                            }
                                            if (ask != 0)
                                            {
                                                ask -= 0.00001M;
                                            }
                                            break;
                                        case "GBPJPY":
                                            if (bid != 0)
                                            {
                                                bid += 0.005M;
                                            }
                                            if (ask != 0)
                                            {
                                                ask -= 0.005M;
                                            }
                                            break;
                                        case "GBPUSD":
                                            if (bid != 0)
                                            {
                                                bid += 0.00001M;
                                            }
                                            if (ask != 0)
                                            {
                                                ask -= 0.00001M;
                                            }
                                            break;
                                        case "AUDJPY":
                                            if (bid != 0)
                                            {
                                                bid += 0.003M;
                                            }
                                            if (ask != 0)
                                            {
                                                ask -= 0.003M;
                                            }
                                            break;
                                        case "AUDUSD":
                                            if (bid != 0)
                                            {
                                                bid += 0.00003M;
                                            }
                                            if (ask != 0)
                                            {
                                                ask -= 0.00003M;
                                            }
                                            break;

                                    }

                                    foreach (IHost ht in _hosts)
                                    {
                                        //log.Info("rate update:"+symbol+","+bid);
                                        Task.Run(() =>
                                        {
                                            ht.UpdateRates(_brokerid, symbol, bid, ask, null);
                                        });
                                    }
                                }
                            }
                        }
                    }
                    log.Info("stream end");
                }
            });

        }

        public bool StartStream(List<string> symbols, CookieContainer cookies, string flashId, string flashHash, string  flashTime, string customerNo)
        {
            log.Debug("Start");
            try
            {
                _start = CBase.GetCurrentMilli();
                Task.Run(() =>
                {

                    string param = "";
                    param += String.Format("{0}={1}&", "connect", "ON");
                    param += String.Format("{0}={1}&", "uniqueNo", flashId);
                    PostData("https://fx-msr.rakuten-sec.co.jp/httpadapter", cookies, param);

                    long tm = CBase.GetCurrentMilli() - _start;
                    string url = string.Format("https://fx-msr.rakuten-sec.co.jp/httpadapter?fq={0}&uniqueNo={1}", tm.ToString(), flashId);
                    List<string> result = PostData(url, cookies, param);
                    string pushKey = "";
                    foreach (string line in result)
                    {
                        string[] items = line.Split('=');
                        if(items[0] == "pushKey")
                        {
                            pushKey = items[1];
                        }
                    }

                    param = "";
                    param += String.Format("{0}={1}&", "msgId","200001");
                    param += String.Format("{0}={1}&", "F010",customerNo);
                    param += String.Format("{0}={1}&", "F020", flashHash);
                    param += String.Format("{0}={1}&", "F030", flashTime);
                    param += String.Format("{0}={1}&", "pushKey", pushKey);
                    param += String.Format("{0}={1}&", "uniqueNo", flashId);

                    PostData("https://fx-msr.rakuten-sec.co.jp/httpadapter",cookies, param);

                    param = "";
                    int[] ids = { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 26, 44 };
                    foreach (int id in ids)
                    {
                        param += String.Format("{0}={1}&", "F010", id);

                    }
                    param += String.Format("{0}={1}&", "msgId", "201001");
                    param += String.Format("{0}={1}&", "pushKey", 1);
                    param += String.Format("{0}={1}&", "uniqueNo", flashId);
                    PostData("https://fx-msr.rakuten-sec.co.jp/httpadapter", cookies, param);


                    while (!stop)
                    {
                        try
                        {

                            tm = CBase.GetCurrentMilli() - _start;
                            string url2 = string.Format("https://fx-msr.rakuten-sec.co.jp/httpadapter?fq={0}&uniqueNo={1}", tm.ToString(), flashId);
                            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url2);// (_demo) ? "https://_demo-mfx.monex.co.jp/fxcmdipresen-otc/app/home" : "https://live-mfx.monex.co.jp/fxcmdipresen-otc/app/home");
                            req.Method = "GET";
                            req.Accept = "*/*";
                            req.ContentType = "application/x-www-form-urlencoded; charset=UTF-8";
                            req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                            req.KeepAlive = true;
                            WebHeaderCollection col = req.Headers;
                            col.Add("Accept-Encoding", "gzip, deflate, br");
                            col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                            col.Add("Pragma", "no-cache");
                            col.Add("Origin", "https://fx.rakuten-sec.co.jp");
                            req.Host = "fx-msr.rakuten-sec.co.jp";
                            req.Referer = "https://fx.rakuten-sec.co.jp/web/PIATT/RunRateBoard.html?"+_start;
                            req.CachePolicy = new HttpRequestCachePolicy(HttpRequestCacheLevel.NoCacheNoStore);
                            req.CookieContainer = cookies;
                            //Console.WriteLine("Get start");
                            using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                            {
                                using (StreamReader reader = new StreamReader(res.GetResponseStream()))
                                {

                                    if (!reader.EndOfStream)
                                    {
                                        string line = reader.ReadLine();
                                        string[] items = line.Split('=');
                                        if (items[0] == "msgId" && items[1] == "201002")
                                        {
                                            int id = 0;
                                            decimal bid = 0M;
                                            decimal ask = 0M;

                                            while (!reader.EndOfStream)
                                            {
                                                line = reader.ReadLine();
                                                if (line == "--")
                                                {
                                                    if (id != 0)
                                                    {
                                                        string symbol;
                                                        if (_main._idToSymbol.TryGetValue(id, out symbol))
                                                        {
                                                            decimal bid0 = bid;
                                                            decimal ask0 = ask;
                                                            Task.Run(() =>
                                                            {
                                                                _host.UpdateRates(_brokerid, symbol, bid0, ask0, null);
                                                            });
                                                        }
                                                        id = 0;
                                                    }
                                                }
                                                else
                                                {
                                                    items = line.Split('=');
                                                    switch(items[0])
                                                    {            
                                                        case "F010":
                                                            id = int.Parse(items[1]);
                                                            break;
                                                        case "F050":
                                                            bid = decimal.Parse(items[1]);
                                                            break;
                                                        case "F060":
                                                            ask = decimal.Parse(items[1]);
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
                            log.Error("Streaming error & restart:" + e.Message);
                            break;
                        }
                        //Thread.Sleep(1000);
                       // Console.WriteLine("Get end");

                    }

                });



            }
#pragma warning disable CS0168 // 変数 'ex' は宣言されていますが、使用されていません
            catch (Exception ex)
#pragma warning restore CS0168 // 変数 'ex' は宣言されていますが、使用されていません
            {
                return false;
            }
            return true;
        }

        public void StopStream()
        {
            log.Debug("Start");
            stop = true;
            Thread.Sleep(1000);
        }
        public void StopMT4Stream()
        {
            log.Debug("Start");
            using (NamedPipeClientStream stream = new NamedPipeClientStream("RK-CONTROL"))
            {
                stream.Connect();
                byte[] data = System.Text.Encoding.ASCII.GetBytes("stop..");
                stream.Write(data, 0, data.Length);
            }
            stop = true;
            Thread.Sleep(1000);
        }

        private List<string> PostData(string url, CookieContainer cookies, string param)
        {
            List<string> result = new List<string>();
            try
            {
                //login start
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
                req.Method = "POST";

                byte[] data = Encoding.ASCII.GetBytes(param);

                req.Accept = "*/*";
                req.ContentType = "application/x-www-form-urlencoded; charset=UTF-8";
                req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                WebHeaderCollection col = req.Headers;
                col.Add("Accept-Encoding", "gzip, deflate, br");
                col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                col.Add("Origin", "https://fx.rakuten-sec.co.jp");
                req.Host = "fx-msr.rakuten-sec.co.jp";
                req.Referer = "https://fx.rakuten-sec.co.jp/web/PIATT/RunRateBoard.html?" + _start;
                req.CookieContainer = cookies;
                req.ContentLength = data.Length;

                using (Stream reqStream = req.GetRequestStream())
                    reqStream.Write(data, 0, data.Length);

                using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                {
                    using (Stream resStream = res.GetResponseStream())
                    using (var reader = new StreamReader(resStream, Encoding.GetEncoding("UTF-8")))
                    while (!reader.EndOfStream)
                    {
                        result.Add(reader.ReadLine());
                    }

                }
            }
            catch (Exception e)
            {
                log.Error("LOg off error:" + e.Message);

            }

            return result;

        }

    }
}
