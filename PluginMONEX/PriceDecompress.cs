using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace PluginMONEX
{
 
    public class PriceDecompress
    {
        public  const string compressStr = "0123456789abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ!$";

        public static  Dictionary<int, string> getCurrencyPair = new Dictionary<int, string>()
        {
            { 0  , "USDJPY" },
            { 1  , "EURJPY" },
            { 2  , "GBPJPY" },
            { 3  , "AUDJPY" },
            { 4  , "NZDJPY" },
            { 5  , "CADJPY" },
            { 6  , "CHFJPY" },
            { 7  , "SGDJPY" },
            { 8  , "EURUSD" },
            { 9  , "GBPUSD" },
            { 10 , "AUDUSD" },
            { 11 , "ZARJPY" },
            { 12 , "HKDJPY" }
        };

        public static PluginBase.PriceInfo result = new PluginBase.PriceInfo();

        /**
         * 圧縮番号に紐づく文字を取得する
        */
        private static char getCompressChar(int number)
        {
            if (0 <= number && number < 64)
            {
                return compressStr[number];
            }
            return '\0';
        }

         /**
         * 圧縮文字に紐づく番号を取得する
         */
        private static int getCompressNumber(char c)
        {
            return compressStr.IndexOf(c);
        }

        /**
         * 圧縮情報を解析し、適切なレート情報に変換します
         */
        public static PluginBase.PriceInfo convert(string body)
        {
            try
            {
                string[] parts = body.Split(',');

                //Console.WriteLine(body);
                //PriceInfo result = new PriceInfo();
                // レートヘッダ情報
                // (1桁目)通貨ペア通番、(2桁目)フラクション桁数、(3桁目)BID取引可能フラグ、(4桁目)ASK取引可能フラグ
                string hd = parts[0].Substring(parts[0].Length - 5);
                var currencyPairNo = int.Parse(hd[0].ToString());
                //var fractionDigits = int.Parse(hd[1].ToString());
                //var bidDealable = hd[2];
                //var askDealable = hd[3];
                //var expMinTradeUnit = int.Parse(hd[4].ToString());
                //var minTradeUnit = (int)Math.Pow(10, expMinTradeUnit);

                // レート情報作成
                var level = 64;

                // 通貨ペア
                result.symbol = getCurrencyPair[currencyPairNo];

                decimal bid = decimal.Parse(decodeToStringNumber(parts[2], level));
                int digit = (result.symbol.Substring(3) == "JPY") ? 1000 : 100000;
                decimal divb = decimal.Parse(parts[4].Substring(1)) / digit;
                result.bid = bid - divb;

                // ASK情報
                string ask = parts[13];
                decimal diva = decimal.Parse(parts[15].Substring(1)) / digit;
                /*int pid = 0;
                for (int i=3; i < parts.Length; i++)
                {
                    if(parts[i].IndexOf(']') >= 0)
                    {
                        ask = parts[i + 1];
                        pid = i + 2;
                        break;
                    }
                } */

                result.ask = bid + (decodeToNumber(ask, level) / digit) + diva;

                result.priceId = parts[3].Substring(0, parts[3].Length - 1);
                //result.priceId = parts[pid].Substring(0, parts[pid].Length - 1);
#pragma warning disable CS0168 // 変数 'e' は宣言されていますが、使用されていません
            }catch(Exception e)
#pragma warning restore CS0168 // 変数 'e' は宣言されていますが、使用されていません
            {
                Console.WriteLine("Error:" + body);
            }
            return result;
        }

        private static int getScale(string v1)
        {
            return v1.Length - v1.IndexOf('.') - 1;
        }

        private static string decodeToStringNumber (string data, int level)
        {

            string sb = "";
            string[] datas = data.Split('.');
            if (datas[0][0] == '-')
            {
                sb +="-";
                datas[0] = datas[0].Substring(1);
            }
            sb +=  decodeToStringInteger(datas[0], level);
            if (datas.Length >= 2)
            {
                // 先頭の'0'を丸めさせない為の処理を実施
                int topZeroLen = 0;
                while (datas[1].Length > topZeroLen && datas[1][topZeroLen] == '0')
                {
                    topZeroLen++;
                }
                sb += ".";
                sb += datas[1].Substring(0, topZeroLen);
                string dec = decodeToStringInteger(datas[1].Substring(topZeroLen), level);
                if (dec != null)
                {
                    sb += dec;
                }
            }
            return sb;
        }

        /**
        * 圧縮された文字列を数値に変換する[少数点(対応)]
        */
        private static decimal decodeToNumber (string data, int level)
        {
            return decimal.Parse(decodeToStringNumber(data, level));
        }

        /**
       * 圧縮された文字列を数字文字列に変換する[少数点(非対応)]
        */
        private static string decodeToStringInteger(string value, int level)
        {
            int result = 0;
            int position = 1;
            for (int index = value.Length - 1; index >= 0; index--)
            {
                var num = getCompressNumber(value[index]);
                result += num * position;
                position *= level;
            }
            return result.ToString();
        }


    }
}
