using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using System.Threading.Tasks;

namespace PluginNikkoFX
{
    //通常注文レスポンス
    [DataContract]
    public class OrderResultConstruct
    {
        //public bool cancel { get; set; }
        //public bool edit{ get; set; }
        public string orderno { get; set; }
        //public string current { get; set; }
        public int side { get; set; }
        public int phase { get; set; }
        //public int orderlots { get; set; }
        public int lots { get; set; }
        //public string mode { get; set; }
        //public string type { get; set; }
        //public decimal orderprice { get; set; }
        //public decimal orderprice2 { get; set; }
        //public decimal trale { get; set; }
        public decimal contractprice { get; set; }
        //public string expire { get; set; }
        public int status { get; set; }
        public string datetime { get;set; }
        //public string datetime2 { get; set; }
        //public string demmy1 { get; set; }
        //public string dummy2 { get; set; }
        //public string dummy3 { get; set; }
        //public string dummy4 { get; set; }
        //public bool dummy5 { get; set; }
    }




}
