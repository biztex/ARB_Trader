//+------------------------------------------------------------------+
//|                                   NamedPipeServerBroadcaster.mq5 |
//|                                      Copyright 2010, Investeo.pl |
//|                                                http:/Investeo.pl |
//+------------------------------------------------------------------+
#property copyright "Copyright 2010, Investeo.pl"
#property link      "http:/Investeo.pl"
#property version   "1.00"
//#property script_show_inputs
#include <CNamedPipes.mqh>

string PreName="RK-";
int recount=0;
bool connected=false;
bool stop = false;
bool controler=false;
bool ratestart=false;
CNamedPipe ratepipe;
CNamedPipe ctrlpipe;


//+------------------------------------------------------------------+
//| Script program start function                                    |
//+------------------------------------------------------------------+
void OnInit()
{
   Print("ID="+ChartID());
   long id = ChartFirst();
   if(ChartNext(id)<0){
      controler=true;
   }   
   else if(ChartGetString(ChartID(), CHART_COMMENT)=="controler"){
      controler=true;
   } 
   if(controler){
      ChartSetString(ChartID(), CHART_COMMENT, "controler");
      Print("Controler Start:"+ChartID());
   }

   if(!controler){
      if(ratepipe.Create(PreName+Symbol())==true)
      {
         Print("Rate Pipe created");
      }else{
         Print("Rate Pipe creat error");
      }
      connected = false;
      EventSetTimer(3);
   }else{
      if(ctrlpipe.Open(PreName + "CONTROL"))
      {
         ctrlpipe.Close();
   
      }
      if(ctrlpipe.Create("RK-CONTROL")==true)
      {
         Print("control Pipe created");
         
      }else{
         Print("control Pipe creat error");
      }
      EventSetTimer(1);
  
   }
}

void OnDeinit(){
   Print("Deinit");
   stop=true;
   EventKillTimer();
   //if(ratepipe.Open(PreName + Symbol())){
   if(controler){
      ctrlpipe.Close();
   }else{
      ratepipe.Close();
   }
}

void OnTick(void)
{
   if(!controler && connected){
      MqlTick outgoing;
      SymbolInfoTick(Symbol(), outgoing);
      ratepipe.WriteTick(outgoing);
      if(!ratestart){
         Print("Rate started");
         ratestart=true;  
      }
   }
  
}


void OnTimer()
{
   if(!controler){
      if(!stop){
         int error = ratepipe.Connect();
         if(error ==0 || error== ERROR_PIPE_CONNECTED){
            if(!connected){
               Print("Rate Pipe client connected");
               connected = true;
            }
         }else if(error == ERROR_BROKEN_PIPE  || error == ERROR_PIPE_BEING_CLOSE){
            ratepipe.Close();
            connected = false;
            ratestart=false;  
            Print("Rate Pipe closed");
            if(ratepipe.Create(PreName+Symbol())==true)
            {
               Print("Rate Pipe recreated");
            }else{
               Print("Rate Pipe recreat error");
            }
         }
      }
   }else{
      error =ctrlpipe.Connect();
      if(error == ERROR_BROKEN_PIPE || error == ERROR_PIPE_BEING_CLOSE){
         ctrlpipe.Close();
         if(ctrlpipe.Create(PreName + "CONTROL")==true)
         {
            Print("Control Pipe recreated");
         }else{
            Print("Control Pipe recreat error");
         }
      }
      string symbol = ctrlpipe.ReadANSI();
      if(symbol != NULL && symbol !=""){
         Print("Symbol="+symbol);
         long id = ChartFirst();   
         if(symbol == "stop.."){
            Print("Stop");
            stop=true;
            symbol = "close.";
         }
         if(symbol == "close."){
            if(id!=ChartID()){
               ChartClose(id);     
            }        
            while(ChartNext(id) >=0){
               id = ChartNext(id);
               if(id!=ChartID()){
                  ChartClose(id);     
               }        
            }
         }else{
            stop=false;
            int fid=-1;
            if(id!=ChartID() && ChartSymbol(id)==symbol){
               fid = id;
            }else{        
               while(ChartNext(id) >=0){
                  id = ChartNext(id);
                  if(id!=ChartID()  && ChartSymbol(id)==symbol){
                     fid=id;
                     break;
                  }
               }
            }
            if(fid == -1 && symbol != NULL && symbol != ""){
               ChartOpen(symbol, PERIOD_D1);     
            }        
         }
      }
   }
}
