#pragma once
#include "layer.h"
#include "player.h"

inline std::wstring decode(const BYTE *data, int maxBytes) {
    wchar_t buf[256]{};
    int n=MultiByteToWideChar(CP_UTF8,0,(const char*)data,maxBytes,buf,255);
    return std::wstring(buf,wcsnlen(buf,n));
}

// Unity sends premultiplied RGBA from the bottom left. GDI+ expects BGRA.
struct ImageData {
    int w,h;
    std::vector<BYTE> pixels;
    std::wstring title;
    ImageData(int width,int height):w(width),h(height),pixels(width*height*4) {}
    void load(const BYTE *src) {
        for (int y=0;y<h;++y) {
            BYTE *p=pixels.data()+(h-1-y)*w*4;
            for (int x=0;x<w;++x,p+=4,src+=4) {
                p[0]=src[2]; p[1]=src[1]; p[2]=src[0]; p[3]=src[3];
            }
        }
    }
    void draw(Gdiplus::Graphics &g, Gdiplus::RectF r) {
        Gdiplus::Bitmap b(w,h,w*4,PixelFormat32bppPARGB,pixels.data());
        g.DrawImage(&b,r);
    }
};

struct View {
    Surface layer;
    ImageData room{640,400}, pictures[2]{{192,144},{192,144}};
    int count=0, choice=0, dismissed=0, listener=255;
    BYTE hits[256]{};
    ULONGLONG until=0;
    bool back=false, framed=false;
    float width=352,height=220,scale=1;
    POINT at{};
    std::wstring caption;

    void dismiss() {
        if (choice) { dismissed=choice; choice=0; caption.clear(); }
    }

    void accept(const Frame &f) {
        memcpy(hits,f.header,256);
        room.load(f.room);
        if (hits[240]) {
            until=0;
            count=hits[240];
            for (int i=0;i<count;++i) {
                pictures[i].title=decode(f.pictures[i],64);
                pictures[i].load(f.pictures[i]+64);
            }
        }
        caption=decode(hits,239);
        choice=hits[253];
        if (choice && choice==dismissed) { choice=0; caption.clear(); }
        if (choice) listener=hits[239];
    }

    int person(float x,float y) const {
        float best=hits[242]*height/255;
        int id=255;
        for (int i=0;i<std::min<int>(hits[241],5);++i) {
            float d=std::hypot(x-hits[243+i*2]*width/255,y-(255-hits[244+i*2])*height/255);
            if (d<best) { best=d; id=i; }
        }
        return id;
    }

    Gdiplus::RectF grip() const { return {width/2-32,height-18,64,18}; }
    Gdiplus::RectF row(int i) const {
        float x=std::clamp(hits[254]*width/255-59,5.f,width-123);
        float y=(255-hits[255])*height/255;
        float top=y+height*.105f;
        if (top+57>height-19) top=std::max(5.f,y-height*.13f-57);
        if (i==2) return {x+178<=width ? x+122 : x-55,top+15,51,27};
        return {x,top+i*30,118,27};
    }
    Gdiplus::RectF paper(bool large) const {
        float s=width/640;
        if (large) return {98*s,20*s,444*s,338*s};
        return {423*s,53*s,88*s,74*s};
    }

    static void pill(Gdiplus::Graphics &g,Gdiplus::RectF box,Gdiplus::Color color,bool outline=false) {
        using namespace Gdiplus;
        float d=std::min(26.f,box.Height);
        GraphicsPath path;
        for (int i=0;i<4;++i) path.AddArc(box.X+((i==1||i==2)?box.Width-d:0),
            box.Y+(i>=2?box.Height-d:0),d,d,float(180+i*90),90.f);
        path.CloseFigure();
        SolidBrush brush(color);
        g.FillPath(&brush,&path);
        if (outline) {
            Pen border(Color(204,36,26,56));
            g.DrawPath(&border,&path);
        }
    }

    static void text(Gdiplus::Graphics &g,const std::wstring &line,Gdiplus::RectF r,float size=13) {
        using namespace Gdiplus;
        Font font(L"Segoe UI",size,FontStyleBold,UnitPixel);
        StringFormat format;
        format.SetAlignment(StringAlignmentCenter);
        format.SetLineAlignment(StringAlignmentCenter);
        format.SetTrimming(StringTrimmingEllipsisCharacter);
        SolidBrush ink(Color(36,26,56));
        g.DrawString(line.c_str(),-1,&font,r,&format,&ink);
    }

    void print(Gdiplus::Graphics &g,int index,bool large) {
        using namespace Gdiplus;
        auto state=g.Save();
        auto r=paper(large);
        float x=r.X+r.Width/2,y=r.Y,s=width/640;
        if (large) {
            float remaining=float(until-GetTickCount64());
            float t=std::clamp(std::min(5000-remaining,remaining)/240.f,0.f,1.f);
            t=t*t*(3-2*t);
            auto thumbnail=paper(false);
            x=t*x+(1-t)*(thumbnail.X+thumbnail.Width/2);
            y=t*y+(1-t)*thumbnail.Y;
            s*=.22f+.78f*t;
        }
        g.TranslateTransform(x,y);
        g.ScaleTransform(s,s);
        if (!large) g.RotateTransform(index ? -10.f : 4.f);
        SolidBrush cream(Color(255,247,222)), pin(Color(255,133,48)), dark(Color(51,41,82));
        Pen edge(Color(48,31,51));
        RectF border=large ? RectF(-222,0,444,338) : RectF(-44,0,88,74);
        g.FillRectangle(&cream,border);
        g.DrawRectangle(&edge,border);
        RectF picture=large ? RectF(-184,12,368,276) : RectF(-39,5,78,58.5f);
        g.FillRectangle(&dark,picture);
        pictures[index].draw(g,picture);
        if (large) text(g,pictures[index].title,{-216,288,432,50},22);
        else if (!index) g.FillRectangle(&pin,-4,-8,8,16);
        g.Restore(state);
    }

    void overlays(Gdiplus::Graphics &g,bool carrying) {
        using namespace Gdiplus;
        if (framed) {
            Pen edge(Color(61,255,255,255));
            g.DrawRectangle(&edge,.5f,.5f,width-1,height-1);
        } else {
            SolidBrush hit(Color(1,0,0,0));
            g.FillRectangle(&hit,grip());
        }
        pill(g,{width/2-26,height-14,52,10},Color(128,0,0,0));
        pill(g,{width/2-18,height-10.5f,36,3},Color(230,255,255,255));
        if (count && !carrying) {
            if (count>1) print(g,1,false);
            print(g,0,false);
            if (GetTickCount64()<until && !choice) { print(g,back,true); return; }
        }
        if (caption.empty()) return;
        Color cream(255,245,217);
        if (choice) {
            auto split=caption.find(L'\n');
            for (int i=0;i<3;++i) {
                pill(g,row(i),cream,true);
                text(g,i==2 ? L"say..." : i ? caption.substr(split+1) : caption.substr(0,split),row(i));
            }
            return;
        }
        Font font(L"Segoe UI",13,FontStyleBold,UnitPixel);
        RectF bounds;
        g.MeasureString(caption.c_str(),-1,&font,RectF(0,0,width-42,100),&bounds);
        float w=std::min(width-20,bounds.Width+24),h=std::min(38.f,bounds.Height)+12;
        float x=hits[254]*width/255,y=(255-hits[255])*height/255,gap=height*.115f;
        bool above=y>=gap+h+12;
        float tip=y+(above ? -gap : gap),edge=tip+(above ? -8 : 8);
        RectF box(std::clamp(x-w/2,5.f,width-w-5),above ? edge-h : edge,w,h);
        float base=std::clamp(x,box.X+14,box.X+w-14);
        PointF tail[]={{base-6,edge},{x,tip},{base+6,edge}};
        SolidBrush fill(cream);
        g.FillPolygon(&fill,tail,3);
        pill(g,box,cream);
        box.Inflate(-8,-2);
        text(g,caption,box);
    }

    bool paint(HWND window,bool carrying) {
        using namespace Gdiplus;
        if (!layer.resize(int(round(width*scale)),int(round(height*scale)))) return false;
        {
            Bitmap canvas(layer.w,layer.h,layer.w*4,PixelFormat32bppPARGB,(BYTE*)layer.pixels);
            Graphics g(&canvas);
            g.SetPageUnit(UnitPixel);
            g.ScaleTransform(scale,scale);
            g.SetSmoothingMode(SmoothingModeAntiAlias);
            g.SetTextRenderingHint(TextRenderingHintAntiAliasGridFit);
            SYSTEMTIME now;
            GetLocalTime(&now);
            float t=std::clamp((420-abs(now.wHour*60+now.wMinute-780))/90.f,0.f,1.f);
            t=t*t*(3-2*t);
            g.Clear(framed ? Color(BYTE(36+t*199),BYTE(26+t*186),BYTE(56+t*130)) : Color(0,0,0,0));
            room.draw(g,{0,0,width,height});
            overlays(g,carrying);
        }
        return layer.present(window,at);
    }
};
