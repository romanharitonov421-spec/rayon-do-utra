using System.Runtime.InteropServices;
using Rayon;

sealed class Desktop : IDisposable
{
    const string Sdl="libSDL2-2.0.so.0";
    [DllImport(Sdl)] static extern int SDL_Init(uint flags);
    [DllImport(Sdl)] static extern void SDL_Quit();
    [DllImport(Sdl)] static extern IntPtr SDL_CreateWindow(string title,int x,int y,int w,int h,uint flags);
    [DllImport(Sdl)] static extern void SDL_DestroyWindow(IntPtr window);
    [DllImport(Sdl)] static extern IntPtr SDL_GetWindowSurface(IntPtr window);
    [DllImport(Sdl)] static extern int SDL_UpdateWindowSurface(IntPtr window);
    [DllImport(Sdl)] static extern IntPtr SDL_CreateRGBSurfaceFrom(IntPtr data,int w,int h,int depth,int pitch,uint r,uint g,uint b,uint a);
    [DllImport(Sdl)] static extern void SDL_FreeSurface(IntPtr image);
    [DllImport(Sdl)] static extern int SDL_UpperBlitScaled(IntPtr image,IntPtr from,IntPtr dest,IntPtr to);
    [DllImport(Sdl)] static extern int SDL_PollEvent(IntPtr buffer);
    [DllImport(Sdl)] static extern IntPtr SDL_GetKeyboardState(out int n);
    [DllImport(Sdl)] static extern int SDL_SetRelativeMouseMode(int on);
    [DllImport(Sdl)] static extern uint SDL_GetRelativeMouseState(out int x,out int y);
    [DllImport(Sdl)] static extern uint SDL_GetWindowFlags(IntPtr window);
    [DllImport(Sdl)] static extern IntPtr SDL_GetError();
    [StructLayout(LayoutKind.Sequential)] struct AudioSpec
    {
        public int freq;
        public ushort format;
        public byte channels,silence;
        public ushort samples,padding;
        public uint size;
        public IntPtr callback,data;
    }
    [DllImport(Sdl)] static extern uint SDL_OpenAudioDevice(IntPtr device,int capture,ref AudioSpec request,out AudioSpec actual,int flags);
    [DllImport(Sdl)] static extern void SDL_PauseAudioDevice(uint device,int pause);
    [DllImport(Sdl)] static extern int SDL_QueueAudio(uint device,short[] data,uint len);
    [DllImport(Sdl)] static extern uint SDL_GetQueuedAudioSize(uint device);
    [DllImport(Sdl)] static extern void SDL_CloseAudioDevice(uint device);
    readonly IntPtr window,surface,events;
    readonly uint audio;
    readonly bool[] previous=new bool[256],held=new bool[256];
    readonly Dictionary<int,short[]> sounds=new();
    public bool Focused {get;private set;}
    public int MouseX,MouseY;
    public uint Mouse;
    public Desktop(Viewport view,IntPtr pixels)
    {
        if(SDL_Init(0x20)!=0)Fail();
        window=SDL_CreateWindow("РАЙОН ДО УТРА    /    09     •     Локальный тир",0x2fff0000,0x2fff0000,1024,576,4);
        if(window==IntPtr.Zero)Fail();
        surface=SDL_CreateRGBSurfaceFrom(pixels,view.Width,view.Height,32,view.Width*4,0xff0000,0xff00,0xff,0);
        if(surface==IntPtr.Zero)Fail();
        events=Marshal.AllocHGlobal(128);
        SDL_SetRelativeMouseMode(1);
        if(SDL_Init(0x10)!=0)return;
        var request=new AudioSpec{freq=22050,format=0x8010,channels=1,samples=512};
        audio=SDL_OpenAudioDevice(IntPtr.Zero,0,ref request,out _,0);
        if(audio!=0)SDL_PauseAudioDevice(audio,0);
    }
    static void Fail()=>throw new InvalidOperationException(Marshal.PtrToStringUTF8(SDL_GetError()));
    public void Play(Flash ev,int id)
    {
        if(audio==0||SDL_GetQueuedAudioSize(audio)>1800)return;
        int key=CombatEffects.Key(ev,id);
        if(key<0)return;
        if(!sounds.TryGetValue(key,out var data))
        {
            data=CombatEffects.MakeNoise(key);
            for(int i=0;i<data.Length;i++)data[i]/=3;
            sounds.Add(key,data);
        }
        SDL_QueueAudio(audio,data,(uint)data.Length*2);
    }
    public bool Poll()
    {
        while(SDL_PollEvent(events)>0)if(Marshal.ReadInt32(events)==0x100)return false;
        var keys=SDL_GetKeyboardState(out int n);
        Array.Copy(held,previous,256);
        for(int i=0;i<Math.Min(n,256);i++)held[i]=Marshal.ReadByte(keys,i)!=0;
        Mouse=SDL_GetRelativeMouseState(out MouseX,out MouseY);
        Focused=(SDL_GetWindowFlags(window)&0x200)!=0;
        return !held[41];
    }
    public bool Down(int key)=>held[key];
    public bool Press(int key)=>held[key]&&!previous[key];
    public void Present()
    {
        if(SDL_UpperBlitScaled(surface,IntPtr.Zero,SDL_GetWindowSurface(window),IntPtr.Zero)!=0)Fail();
        if(SDL_UpdateWindowSurface(window)!=0)Fail();
    }
    public void Dispose()
    {
        if(audio!=0)SDL_CloseAudioDevice(audio);
        SDL_SetRelativeMouseMode(0);
        Marshal.FreeHGlobal(events);
        SDL_FreeSurface(surface);
        SDL_DestroyWindow(window);
        SDL_Quit();
    }
}
