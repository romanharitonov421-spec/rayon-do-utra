#pragma once

#include <cmath>
#include <cstddef>
#include <cstdint>
#include <vector>

// The UE socket receives arbitrary TCP chunks. Split bytes before decoding UTF-8,
// so a chunk boundary in a multibyte callsign cannot corrupt the packet.
namespace PhoenixProtocol
{
inline constexpr int Version=1;
inline constexpr int MaxFrame=256*1024;
inline constexpr int DoorCount=117;
inline constexpr double UnitCm=2.5;

class Decoder
{
    std::vector<std::uint8_t> Buffer;
public:
    template<class Receive>
    bool Feed(const std::uint8_t* Data,std::size_t Size,Receive OnFrame)
    {
        std::size_t First=0;
        for (std::size_t I=0;I<Size;++I)
        {
            if (Data[I]!=10) continue;
            const std::size_t Count=I-First;
            if (Buffer.size()+Count==0 || Buffer.size()+Count>=MaxFrame) return false;
            Buffer.insert(Buffer.end(),Data+First,Data+I);
            if (!OnFrame(Buffer.data(),static_cast<int>(Buffer.size()))) return false;
            Buffer.clear();
            First=I+1;
        }
        if (Buffer.size()+(Size-First)>=MaxFrame) return false;
        if (First<Size) Buffer.insert(Buffer.end(),Data+First,Data+Size);
        return true;
    }
};

inline int Clip(int Movement,int Weapon,bool Kneeling,bool Rest)
{
    if (Rest) return 0;
    if (Weapon<0 || Weapon>=5) return Movement>=0 && Movement<=2 ? Movement:0;
    return 3+(Kneeling?6:0)+(Weapon==3?2:Weapon==4?4:0)+(Movement==1?1:0);
}

struct XYZ {double X,Y,Z;};
inline XYZ ToEngine(double X,double Y,double Z)
{
    return {X*UnitCm,-Y*UnitCm,Z*UnitCm};
}

struct DoorPose {double Z,ScaleY,ScaleZ;};
inline DoorPose Hatch(double Width,double Percent)
{
    const double Fraction=Percent<0?0:Percent>100?1:Percent*.01;
    return {Fraction*114*UnitCm,Width/116.,1.-Fraction};
}

inline bool InCabin(bool Express,int Lift,double Z,double DeckZ)
{
    return Express || (Lift>=0 && std::abs(Z-UnitCm-DeckZ)>.2);
}
}
