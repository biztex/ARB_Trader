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
using System.Net;
using System.Net.Cache;
using System.Threading;
using System.Web;

namespace PluginSBIFX
{
    public class Quote
    {
        log4net.ILog log = log4net.LogManager.GetLogger(System.Reflection.MethodBase.GetCurrentMethod().DeclaringType);


        private static List<IHost> _hosts = new List<IHost>();
        public Dictionary<string, BidAsk> _lastBidask300 = new Dictionary<string, BidAsk>();
        public Dictionary<string, BidAsk> _lastBidask100 = new Dictionary<string, BidAsk>();
        public Dictionary<string, BidAsk> _lastBidask999 = new Dictionary<string, BidAsk>();

#pragma warning disable CS0414 // フィールド 'Quote.client' が割り当てられていますが、値は使用されていません
        private static DdeClient client = null;
#pragma warning restore CS0414 // フィールド 'Quote.client' が割り当てられていますが、値は使用されていません
        private IHost _host;
        private int _brokerid;
        private bool stop;
        private Dictionary<string, decimal> spld = new Dictionary<string, decimal>();
        private Main _main;


        public Quote(IHost h, int id,Main main)
        {
            _host = h;
            _brokerid = id;
            _main = main;
            stop = false;
        }


        public bool StartStream(List<string> symbols, CookieContainer cookies)
        {
            log.Debug("Start");
            try
            {
                long start = CBase.GetCurrentMilli();
                Task.Run(() =>
                {
                    System.Globalization.CultureInfo ci =
                       new System.Globalization.CultureInfo("en-US");
                    while (!stop)
                    {
                        try
                        {

                            long tm = CBase.GetCurrentMilli();
                            string time = DateTime.Now.ToString("ddd MMM d HH:mm:ss GMT 0900 yyyy", ci);
                            string url2 = $"https://trade.sbifxt.co.jp/api_fxt/HttpApi/Rate.aspx?GUID=Rate_{Main.getGuid()}&_={CBase.GetCurrentMilli()}";
                            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url2);
                            req.Method = "GET";
                            req.Accept = "text/plain, */*; q=0.01";
                            req.ContentType = "application/x-www-form-urlencoded; charset=UTF-8";
                            req.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/56.0.2924.87 Safari/537.36";
                            req.KeepAlive = true;
                            WebHeaderCollection col = req.Headers;
                            col.Add("Accept-Encoding", "gzip, deflate, br");
                            col.Add("Accept-Language", "ja,en-US;q=0.8,en;q=0.6");
                            col.Add("Pragma", "no-cache");
                            req.Host = "trade.sbifxt.co.jp";
                            req.Referer = "https://trade.sbifxt.co.jp/aweb/home.jsp";
                            req.CachePolicy = new HttpRequestCachePolicy(HttpRequestCacheLevel.NoCacheNoStore);
                            req.CookieContainer = cookies;
                            using (HttpWebResponse res = (HttpWebResponse)req.GetResponse())
                            {
                                using (var reader = new StreamReader(res.GetResponseStream(), Encoding.GetEncoding("shift_jis")))
                                {

                                    while (!reader.EndOfStream && !stop)
                                    {
                                        string line = reader.ReadLine();
                                        string[] items = line.Split('\t');
                                        if (items[0] == "RATE")
                                        {
                                            if (!reader.EndOfStream)
                                            {
                                                line = reader.ReadLine();
                                            }
                                        }
                                        else  if(symbols.Contains(items[0]))
                                        {
                                            try
                                            {
                                                string symbol = items[0];
                                                int lots =0;
                                                _main._symbolToLots.TryGetValue(symbol, out lots) ;

                                                decimal lts = decimal.Parse(items[10]);
                                                string rid = items[13];
                                                decimal bid = decimal.Parse(items[4]); 
                                                decimal ask = decimal.Parse(items[5]); 
                                                if (lots <= 1000)
                                                {
                                                    if (lts == 1000000)
                                                    {
                                                        //Console.WriteLine($"[{symbol}]100 ask:{ask}-bid:{bid}={ask - bid}");
                                                        Task.Run(() =>
                                                        {
                                                            _host.UpdateRates(_brokerid, symbol, bid, ask, rid);
                                                        });
                                                    }
                                                }
                                                else if (lots >= 1001 && lots<=3000)
                                                {
                                                    if (lts == 3000000)
                                                    {
                                                        //Console.WriteLine($"[{symbol}]300 ask:{ask}-bid:{bid}={ask - bid}");
                                                        Task.Run(() =>
                                                        {
                                                            _host.UpdateRates(_brokerid, symbol, bid, ask, rid);
                                                        });
                                                    }
                                                }
                                                else if (lots >= 3001)
                                                {
                                                    if (lts > 3000000)
                                                    {
                                                        //Console.WriteLine($"[{symbol}]{lts} ask:{ask}-bid:{bid}={ask - bid}");
                                                        Task.Run(() =>
                                                        {
                                                            _host.UpdateRates(_brokerid, symbol, bid, ask, rid);
                                                        });
                                                    }
                                                }
                                            }
                                            catch (Exception e)
                                            {
                                                log.Error("Rate vStreaming error:" + e.Message);
                                            }
                                        } 
                                    }
                                }
   
                            }
                        }
                        catch (Exception e)
                        {
                            log.Error("Streaming error & restart:" + e.Message);
                            _host.SetErrorAndRestart("レートの配信が停止しましたので再接続します", 30);
                            break;
                        }
                        Thread.Sleep(1000);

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

  
    }
}
