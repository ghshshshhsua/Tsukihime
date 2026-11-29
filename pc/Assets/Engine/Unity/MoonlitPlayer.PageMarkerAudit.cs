using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Moonlit.Core;
using UnityEngine;
namespace Moonlit.Unity
{
    public sealed partial class MoonlitPlayer
    {
        [Serializable] sealed class PageMarkerGolden {public bool passed;public PageMarkerSample[] samples;}
        [Serializable] sealed class PageMarkerSample {public int width,height,windowType,pageEnds;public uint packedColor;public float[] endPen,physicalPosition,physicalSize;public int[] quantizedLogicalPen;}
        [Serializable] sealed class PageMarkerRuntimeInputs {public List<PageMarkerRuntimeSample> samples=new List<PageMarkerRuntimeSample>();}
        [Serializable] sealed class PageMarkerRuntimeSample {public int width,height;public int[] inputBits,roundedProductBits,roundedQuotientBits,expectedLogical,actualLogical;public string unroundedDoubleY;public float physicalError;}
        // Adds six checks; call after the existing wrapped-marker body check.
        void AuditNativePageMarker()
        {
            var source=JsonUtility.FromJson<PageMarkerGolden>(File.ReadAllText(Path.Combine(SmokeRoot,"native-text-marker-reference.json")));
            float maxError=0;bool styles=source.passed;var runtimeInputs=new PageMarkerRuntimeInputs();
            foreach(var sample in source.samples)
            {
                var actual=NativePageMarker.FromPhysicalEndPen(sample.endPen[0],sample.endPen[1],sample.width,sample.height,sample.windowType,sample.pageEnds!=0);
                maxError=Mathf.Max(maxError,Mathf.Abs(actual.x-sample.physicalPosition[0]),Mathf.Abs(actual.y-sample.physicalPosition[1]),Mathf.Abs(actual.width-sample.physicalSize[0]),Mathf.Abs(actual.height-sample.physicalSize[1]));
                styles&=actual.logicalX==sample.quantizedLogicalPen[0]&&actual.logicalY==sample.quantizedLogicalPen[1]&&actual.alphaByte==(int)((uint)sample.packedColor>>24);
                int px=BitConverter.SingleToInt32Bits(sample.endPen[0]*640f),py=BitConverter.SingleToInt32Bits(sample.endPen[1]*448f);
                runtimeInputs.samples.Add(new PageMarkerRuntimeSample{width=sample.width,height=sample.height,inputBits=new[]{BitConverter.SingleToInt32Bits(sample.endPen[0]),BitConverter.SingleToInt32Bits(sample.endPen[1])},roundedProductBits=new[]{px,py},roundedQuotientBits=new[]{BitConverter.SingleToInt32Bits(BitConverter.Int32BitsToSingle(px)/sample.width),BitConverter.SingleToInt32Bits(BitConverter.Int32BitsToSingle(py)/sample.height)},expectedLogical=sample.quantizedLogicalPen,actualLogical=new[]{actual.logicalX,actual.logicalY},unroundedDoubleY=((double)sample.endPen[1]*448/sample.height).ToString("R",CultureInfo.InvariantCulture),physicalError=Mathf.Max(Mathf.Abs(actual.x-sample.physicalPosition[0]),Mathf.Abs(actual.y-sample.physicalPosition[1]))});
            }
            File.WriteAllText(Path.Combine(SmokeRoot,"page-marker-runtime-inputs-"+Screen.width+"x"+Screen.height+".json"),JsonUtility.ToJson(runtimeInputs,true));
            AuditCheckResult("marker positions and size match36 original descriptor samples",source.samples.Length==36&&maxError<.0002f,"max physical error="+maxError);
            AuditCheckResult("marker quantization type and alpha match original",styles,"36 original end-pen/caller/draw samples");
            var priorMachine=machine;
            try
            {
                var fixture=new Chapter{format=1,entryScene=1,firstDayScene=1,media=chapter.media,animations=chapter.animations,filters=chapter.filters,lines=new[]{new Line{id=0,ja="標識"}},scenes=new[]{new Scene{id=1,name="marker F822 fixture",sha256="isolated marker",commands=new[]{new Command{op="ZZ",args=new[]{"START"}},new Command{op="WKST",args=new[]{"F822","eq","1"}},new Command{op="ZM",args=new[]{"$0"}}}}}};
                machine=new StoryMachine(fixture);machine.Step();machine.Step();
                var pens=(body as NativeBodyText).Pens.ToArray();int last=body.text.Length-1;var pen=NativeBodyText.Pen(body,last);float advance=NativeBodyText.Advance(body,last);
                float x=(body.rectTransform.anchoredPosition.x+pen.x+advance)*Screen.width/1920f,y=-(body.rectTransform.anchoredPosition.y+pen.y)*Screen.height/1080f;
                int windowType=(short)(int)machine.Get("F822");
                machine.State.pageEnds=false;for(int frame=0;frame<10;frame++)TickNativePageMarkerDisplay(1);UpdateNativeUi();var line=NativePageMarker.FromPhysicalEndPen(x,y,Screen.width,Screen.height,windowType,false);var linePosition=pageIndicator.rectTransform.anchoredPosition;
                AuditCheckResult("actual UI line marker matches native end-pen branch",Vector2.Distance(linePosition,new Vector2(line.x*1920/Screen.width,-line.y*1080/Screen.height))<.001f&&((Color32)pageIndicator.color).a==line.alphaByte,"position="+linePosition+" alpha="+((Color32)pageIndicator.color).a);
                machine.State.pageEnds=true;TickNativePageMarkerDisplay(1);UpdateNativeUi();var final=NativePageMarker.FromPhysicalEndPen(x,y,Screen.width,Screen.height,windowType,true);
                AuditCheckResult("actual UI page marker uses native half-alpha and size",((Color32)pageIndicator.color).a==127&&Vector2.Distance(pageIndicator.rectTransform.sizeDelta,new Vector2(final.width*1920/Screen.width,final.height*1080/Screen.height))<.001f,"size="+pageIndicator.rectTransform.sizeDelta+" alpha="+((Color32)pageIndicator.color).a);
                var old=body.rectTransform.anchoredPosition+pen+new Vector2(advance+8,-NativeBodyText.Size(body)*.18f);
                AuditCheckResult("old font-fraction marker offset negative control rejected",Vector2.Distance(old,pageIndicator.rectTransform.anchoredPosition)>.25f,"old="+old+" actual="+pageIndicator.rectTransform.anchoredPosition);
                AuditCheckResult("marker presentation preserves shared glyph pens",pens.SequenceEqual((body as NativeBodyText).Pens),"original body/fallback/ruby pen array unchanged");
            }
            finally{machine=priorMachine;UpdateNativeUi();}
        }
    }
}
