using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;

namespace DarkWoods
{
    /// <summary>Simple dialogue markup. Timing is based on spoken text, never on tag length.</summary>
    internal sealed class SonnyLine
    {
        [Flags] enum Accent { None=0, Gold=1, Big=2, Tilt=4, Shake=8, Glitch=16, Warn=32 }
        // The per-glyph animation writes over TMP's base color. Keep tones legible on dark outlines.
        static readonly Color32 Body=EndflowerUI.Ivory;
        static readonly Color32 Emphasis=EndflowerUI.WarnAmber;
        static readonly Color32 Warning=Color.Lerp(EndflowerUI.PolarRed,EndflowerUI.Ivory,.4f);
        static readonly Color32 Interference=Color.Lerp(EndflowerUI.PolarBlue,EndflowerUI.Ivory,.5f);
        static readonly Regex Tags = new(@"\*\*|</?(?:big|gold|tilt|shake|glitch|warn|beat)>",RegexOptions.IgnoreCase);
        const string Stops = "，。？！；、：…,.!?; ";
        const int Limit = 20;
        readonly List<Accent> styles = new();
        readonly List<int> pages = new() { 0 };
        public readonly string Plain;
        internal float VoiceDuration;
        public float Duration => VoiceDuration>0?VoiceDuration:Mathf.Clamp(.95f + Plain.Length * .155f, 2.05f, 13f);
        public int Count => pages.Count - 1;
        public int PageLength(int i) => pages[i+1]-pages[i];
        public string Page(int i) => Plain.Substring(pages[i],PageLength(i));

        public static bool IsAnswer(string line) =>
            line.StartsWith("?") || (line.Length>1 && line[1]=='.' && line[0]>='A' && line[0]<='C');

        public static string Answer(string line) =>
            line.Substring(line.StartsWith("?") ? 1 : IsAnswer(line) ? 2 : 0).TrimStart();

        public SonnyLine(string line)
        {
            var text = new StringBuilder(line.Length);
            var breaks=new List<int>();
            Accent active=0;
            bool strong=false;
            int cursor=0;
            void Append(int end)
            {
                for(;cursor<end;cursor++)
                {
                    styles.Add(active | (strong ? Accent.Gold | Accent.Big : 0));
                    text.Append(line[cursor]);
                }
            }
            foreach (Match match in Tags.Matches(line))
            {
                Append(match.Index);
                string tag=match.Value;
                if(tag=="**") strong=!strong;
                else if(tag.Equals("<beat>",StringComparison.OrdinalIgnoreCase))breaks.Add(text.Length);
                else if(Enum.TryParse(tag.Trim('<','/','>'),true,out Accent accent))
                    active=tag[1]=='/' ? active & ~accent : active | accent;
                cursor+=match.Length;
            }
            Append(line.Length);
            Plain=text.ToString();
            breaks.Add(Plain.Length);
            int start=0;
            foreach(int boundary in breaks)
            {
                if(boundary<=start)continue;
                while(start+Limit<boundary)
                {
                    int end=start+Limit;
                    // Keep short emphasis spans, Latin words and punctuation together.
                    for(int j=end;j>=start+6;j--)
                    {
                        if(Stops.IndexOf(Plain[j-1])<0 || Joined(j))continue;
                        end=j;break;
                    }
                    while(end>start+3 && Joined(end))end--;
                    if(end<=start+3)end=start+Limit;
                    while(end<boundary && (Stops.IndexOf(Plain[end])>=0 || "）】”」".IndexOf(Plain[end])>=0))end++;
                    if(end>=boundary)break;
                    pages.Add(end);
                    start=end;
                }
                pages.Add(boundary);
                start=boundary;
            }
            if(pages.Count==1)pages.Add(0);
        }

        bool Joined(int i) => (styles[i]!=0 && styles[i-1]==styles[i]) ||
            (Plain[i]<128 && Plain[i-1]<128 && char.IsLetterOrDigit(Plain[i]) && char.IsLetterOrDigit(Plain[i-1])) ||
            char.IsLowSurrogate(Plain[i]) || "（【“「".IndexOf(Plain[i-1])>=0;

        public int At(float elapsed, out float age, out float span)
        {
            // A short last word still needs enough time to pop in and settle.
            float unit=Duration/(Plain.Length + 3f*Count);
            int page=0;
            while(page+1<Count && elapsed >= (pages[page+1]+3f*(page+1))*unit)page++;
            age=elapsed-(pages[page]+3f*page)*unit;
            span=(pages[page+1]-pages[page]+3f)*unit;
            return page;
        }

        static Color32 Tone(Accent style) => (style & Accent.Warn)!=0 ? Warning :
            (style & Accent.Gold)!=0 ? Emphasis : Body;

        public string RichAnswer()
        {
            var text = new StringBuilder();
            Color32 current=Body;
            for(int i=0;i<Plain.Length;i++)
            {
                var next=Tone(styles[i]);
                if(!next.Equals(current))
                {
                    if(!current.Equals(Body))text.Append("</color>");
                    if(!next.Equals(Body))text.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(next)).Append('>');
                    current=next;
                }
                text.Append(Plain[i]);
            }
            if(!current.Equals(Body))text.Append("</color>");
            return text.ToString();
        }

        public void Animate(TMP_TextInfo info, TMP_MeshInfo[] original, int page, float age, float span)
        {
            int start=pages[page], length=pages[page+1]-start;
            float delay=Mathf.Min(.078f,span*.57f/Mathf.Max(1,length-1));
            float fade=Mathf.SmoothStep(0,1,Mathf.InverseLerp(0,Mathf.Min(.24f,span*.22f),span-age));
            for(int i=0;i<info.characterCount;i++)
            {
                var glyph=info.characterInfo[i];
                if(!glyph.isVisible || glyph.index>=length) continue;
                Accent style=styles[start+glyph.index];
                float t=age-glyph.index*delay;
                float appear=Mathf.SmoothStep(0,1,t/.135f);
                float scale=(.81f+.19f*appear+.1f*Mathf.Sin(Mathf.PI*Mathf.Clamp01(t/.235f)))*
                    ((style & Accent.Big)!=0 ? 1.13f : 1);
                Vector3 offset=Vector3.up*((appear-1)*11f+(1-fade)*7);
                Color32 ink=Tone(style);
                if((style & Accent.Shake)!=0 && t<.55f)
                    offset+=new Vector3(Mathf.Sin(i*4+t*79),Mathf.Cos(i*3+t*101),0)*Mathf.Clamp01(1-t/.55f)*2.9f;
                if((style & Accent.Glitch)!=0 && t<.34f && Mathf.Sin(i*7+Mathf.Floor(t*30)*11)>.15f)
                {
                    offset.x+=Mathf.Sin(i*8+14*t)*6f;
                    ink=Interference;
                    ink.a=166;
                }
                ink.a=(byte)(ink.a*appear*fade);
                int m=glyph.materialReferenceIndex, v=glyph.vertexIndex;
                var src=original[m].vertices;
                var dst=info.meshInfo[m];
                Vector3 pivot=(src[v]+src[v+2])*.5f;
                for(int k=v;k<v+4;k++)
                {
                    var p=(src[k]-pivot)*scale;
                    if((style & Accent.Tilt)!=0)p.x+=p.y*.17f;
                    dst.vertices[k]=pivot+p+offset;
                    dst.colors32[k]=ink;
                }
            }
        }
    }
}
