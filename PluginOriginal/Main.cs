using PluginBase;
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;

namespace PluginOriginal
{
    public class Main : PluginBase.CBase, PluginBase.IClient
    {
        log4net.ILog log = log4net.LogManager.GetLogger(System.Reflection.MethodBase.GetCurrentMethod().DeclaringType);


   
        public Main()
         {

            ConcurrentTime = 3000;
            RejectedWaitTime = 3000;

        }
        override
        public string Name
        {
            get
            {
                return CBase.ORIGINAL;
            }
        }
        override

        public string Prefix {
            get
            {
                return "ORIGINAL";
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
        override
        public int QuoterId
        {
            get
            {
                return Brokers.ORIGINAL1;
            }
        }

        public bool Tradable { get { return false; } }

        override
        protected string Start(List<string> symbols, string id, string password, bool dm, bool closeall, bool dmy)
        {
            log.Info("Start");
            return null;
        }
        override
        public void Stop()
        {
            log.Info("Start");
        }
        [MethodImpl(MethodImplOptions.Synchronized)]
        public OrderResult QueryNewOrder(string symbol, int lots, int side, int type, int cross, decimal rate, decimal slip, string extra)
        {
            DateTime intime = DateTime.Now;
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

        [MethodImpl(MethodImplOptions.Synchronized)]
        public OrderResult QueryCancelLimitOrder(string ordernum)
        {

            return null;

        }

        [MethodImpl(MethodImplOptions.Synchronized)]
        public OrderResult QueryAllCloseOrder(string symbol, int lots, int side,  decimal bidrate, decimal askrate, decimal slip, string extra)
        {
            DateTime intime = DateTime.Now;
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


  
    }
}
