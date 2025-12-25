using PluginBase;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Threading;
using System.Net;
using System.Net.Cache;
//using NDde.Client;

namespace PluginGaikaEx
{
    public class Quote
    {
        log4net.ILog log = log4net.LogManager.GetLogger(System.Reflection.MethodBase.GetCurrentMethod().DeclaringType);

        private const int ASK = 3;
        private const int ASKLOW = 7;
        private const int BID = 2;
        private const int BIDHIGH = 6;
        private const int BIDOPEN = 5;
        private const int BUYSWAP = 8;
        private const int CHANGE = 4;
        private const int CURRENCYPAIRCODE = 1;
        private const int CURRENCYPAIRNAME = 0;
        private const int DECIMALPOINT = 11;
        private const int JPYCONVERTCD = 12;
        private const int SELLSWAP = 9;
        private const int STATUS = 10;
        //private DdeClient client = null;
        private IHost _host;
        private int _brokerid;
        private bool stop;
        private Main _main;
        private string _agent = "Mozilla/5.0 (Windows NT 10.0; WOW64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/102.0.0.0 Safari/537.36";
        private System.Threading.Timer heartbeatTimer;


        public Quote(IHost h, int id, Main main)
        {
            _host = h;
            _brokerid = id;
            stop = false;
            _main = main;
        }

        public bool StartStream(List<string> symbols, CookieContainer cookies)
        {
            log.Debug("Start");
            stop = false;
            try
            {
                Task.Run((Action)(() =>
                {

                    while (!stop)
                    {
                        try
                        {

                            //HttpWebRequest req = (HttpWebRequest)WebRequest.Create("https://gaikaex.net/quote.txt");
                            HttpWebRequest req = (HttpWebRequest)WebRequest.Create("https://gaikaex.net/quote.json");
                            req.Method = "POST";
                            req.Accept = "*/*";
                            req.UserAgent = _agent;
                            req.KeepAlive = true;
                            WebHeaderCollection col = req.Headers;
                            col.Add("Accept-Encoding", "gzip, deflate, br");
                            col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                            col.Add("X-Requested-With", "XMLHttpRequest");
                            col.Add("Origin", "https://gaikaex.net");
                            req.Host = "gaikaex.net";
                            req.Referer = "https://gaikaex.net/servlet/lzca.pc.cfr001.servlet.CFr00101?AKEY=Fr00101.Fr00104";
                            req.CookieContainer = cookies;
                            req.ContentLength = 0;
                            string items=null;
                            using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                            {
                                //log.Debug("res"+res.ToString());
                                using (Stream sr = res.GetResponseStream())
                                {
                                    Stream s2 = sr;
                                    if (res.ContentEncoding.ToLower().Contains("gzip"))
                                        s2 = new GZipStream(sr, CompressionMode.Decompress);
                                    else if (res.ContentEncoding.ToLower().Contains("deflate"))
                                        s2 = new DeflateStream(sr, CompressionMode.Decompress);
                                    using (var reader = new StreamReader(s2, Encoding.GetEncoding("UTF-8")))
                                    {
                                        items = reader.ReadToEnd();

                                    }

                                }

                            }
                            if (items != null)
                            {
                                /*
                                                                string[] rates = items.Split('\t');
                                                                int count = 0;
                                                                for (int i = 2; i < rates.Length; i += 13)
                                                                { 
                                                                    string symbol = rates[i + CURRENCYPAIRNAME].Replace("/","");
                                                                    if (symbols.Contains(symbol))
                                                                    {
                                                                        decimal bid = decimal.Parse(rates[i + BID]);
                                                                        decimal ask = decimal.Parse(rates[i + ASK]);
                                                                        Task.Run(() =>
                                                                        {
                                                                            _host.UpdateRates(_brokerid, symbol, bid, ask, null);
                                                                        });
                                                                        if (!_main.latest_busy)
                                                                        {
                                                                            _main.latest_symbol = symbol;
                                                                            _main.latest_rate = bid;
                                                                        }
                                                                        count++;
                                                                        if (count >= symbols.Count)
                                                                        {
                                                                            break;
                                                                        }
                                                                    }
                                                                }
                                */
                                if(items.Length>9)
                                {
                                    string symbol = "USDJPY";
                                    string rates = items.Substring(items.IndexOf("\"rate\":{") + 9);
                                    string[] rate = rates.Split(',');
                                    decimal bid = decimal.Parse(rate[2]);
                                    decimal ask = decimal.Parse(rate[3]);
                                    Task.Run(() =>
                                    {
                                        _host.UpdateRates(_brokerid, symbol, bid, ask, null);
                                    });
                                    if (!_main.latest_busy)
                                    {
                                        _main.latest_symbol = symbol;
                                        _main.latest_rate = bid;
                                    }
                                }
                                else
                                {
                                    log.Info("items lengh:" + items.Length);
                                }
                            }

                        }
                        catch (Exception e)
                        {
                            log.Error("Streaming error & restart:" + e.Message);
                            break;
                        }
                        Thread.Sleep(300);
                        // Console.WriteLine("Get end");

                    }

                }));



            }
            catch (Exception ex)
            {
                log.Error(ex.Message);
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

    }
}
