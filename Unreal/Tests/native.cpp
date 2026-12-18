#include "../Source/Phoenix/FlightProtocol.h"
#include <cassert>
#include <fstream>
#include <iostream>
#include <set>
#include <string>

int main(int argc,char** argv)
{
    using namespace PhoenixProtocol;
    const auto Feet=ToEngine(0,0,301);
    assert(Feet.Z==752.5 && !InCabin(false,0,Feet.Z,750));
    assert(InCabin(false,1,Feet.Z+11.25,750));
    assert(InCabin(true,-1,Feet.Z,750));
    for (const int width : {86,100,116,148,152,164})
        for (int gap=0;gap<=100;++gap)
        {
            const auto part=Hatch(width,gap);
            assert(std::abs(part.Z+285*part.ScaleZ-285)<1.e-6);
            assert(std::abs(part.ScaleY*116-width)<1.e-6);
        }
    for (int x=-5400;x<2800;x+=81)
        for (int y=-1090;y<1850;y+=93)
        {
            const auto e=ToEngine(x,y,601);
            // The authored GLB basis is (-port, up, -forward), in metres.
            const double gx=-y*.025,gy=601*.025,gz=-x*.025;
            assert(std::abs(e.X+gz*100)<1.e-6 && std::abs(e.Y-gx*100)<1.e-6 && std::abs(e.Z-gy*100)<1.e-6);
        }
    std::set<int> clips;
    for (int move=0;move<3;++move)
        for (int weapon=-1;weapon<5;++weapon)
            for (const bool kneel : {false,true})
            {
                assert(Clip(move,weapon,kneel,true)==0);
                clips.insert(Clip(move,weapon,kneel,false));
            }
    assert(clips.size()==15 && *clips.begin()==0 && *clips.rbegin()==14);
    std::vector<std::string> frames={"{\"Позывной\":\"Связист\"}","{\"cmd\":\"use\"}"};
    for (int i=1;i<argc;++i)
    {
        std::ifstream input(argv[i],std::ios::binary);
        std::string line;
        assert(std::getline(input,line));
        frames.push_back(line);
    }
    std::string wire;
    for (const auto& s:frames) wire+=s+"\n";
    for (const std::size_t width:{1,2,3,7,128,513,1536,16384,500000})
    {
        Decoder decoder;
        std::size_t count=0;
        for (std::size_t offset=0;offset<wire.size();offset+=width)
            assert(decoder.Feed(reinterpret_cast<const std::uint8_t*>(wire.data()+offset),std::min(width,wire.size()-offset),
                [&](const std::uint8_t* p,int n)
                {
                    return count<frames.size() && frames[count++]==std::string(reinterpret_cast<const char*>(p),n);
                }));
        assert(count==frames.size());
    }
    Decoder d;
    auto accept=[](const std::uint8_t*,int){return true;};
    const std::uint8_t line[1]={10};
    assert(!d.Feed(line,1,accept));
    std::vector<std::uint8_t> bytes(MaxFrame,'A');
    assert(!d.Feed(bytes.data(),bytes.size(),accept));
    assert(d.Feed(bytes.data(),MaxFrame-1,accept) && d.Feed(line,1,accept));
    const std::uint8_t bad[3]={'{','}',10};
    assert(!d.Feed(bad,3,[](const std::uint8_t*,int){return false;}));
    std::cout<<"PASS native | coordinate basis, cabin, 606 door poses, 15 clips, "<<frames.size()
             <<" frames in 9 fragmentation patterns, size ceiling\n";
}
