using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using System.Threading.Tasks;

namespace PluginCentral
{
    //通常注文レスポンス
    [DataContract]
    public class OrderResultConstruct
    {
        public int status { get; set; }
        public decimal price { get; set; }
        public string orderno { get; set; }
        public string datetime { get;set; }
        public string messagecd { get; set; }
        public string message { get; set; }
        public string sessionid { get; set; }
        public string redirecturl { get; set; }
    }



  
}
