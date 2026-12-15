// Распаковщик LZMA (формат «.lzma»): сжимает сильнее zip, поэтому установщик меньше.
// Написан по открытому описанию формата (LZMA specification, Igor Pavlov, public domain).
using System;
using System.IO;

/// <summary>Поток для чтения: распаковывает данные по мере надобности.</summary>
class LzmaReader : Stream
{
    readonly Stream _in;
    readonly byte[] _buf = new byte[1 << 16];
    int _bufPos, _bufLen;
    readonly byte[] _win;
    readonly int _winSize;
    int _pos, _readPos, _ready;
    bool _full;
    long _left, _total;
    uint _range, _code;
    readonly int _lc, _lp, _pb;

    static ushort[] P(int n) { var p = new ushort[n]; for (int i = 0; i < n; i++) p[i] = 1024; return p; }
    static ushort[][] PP(int k, int n) { var p = new ushort[k][]; for (int i = 0; i < k; i++) p[i] = P(n); return p; }

    class LenDec
    {
        public readonly ushort[] Choice = P(2), High = P(256);
        public readonly ushort[][] Low = PP(16, 8), Mid = PP(16, 8);
    }

    readonly ushort[] _lit;
    readonly ushort[] _isMatch = P(192), _isRep = P(12), _repG0 = P(12), _repG1 = P(12), _repG2 = P(12), _rep0Long = P(192);
    readonly ushort[][] _slot = PP(4, 64);
    readonly ushort[] _align = P(16), _posDec = P(128);
    readonly LenDec _len = new LenDec(), _repLen = new LenDec();
    uint _rep0, _rep1, _rep2, _rep3;
    int _state;

    public LzmaReader(Stream input)
    {
        _in = input;
        int d = In();
        _lc = d % 9; d /= 9; _lp = d % 5; _pb = d / 5;
        uint dict = 0;
        for (int i = 0; i < 4; i++) dict |= (uint)In() << (8 * i);
        ulong size = 0;
        for (int i = 0; i < 8; i++) size |= (ulong)In() << (8 * i);
        _left = size == ulong.MaxValue ? long.MaxValue : (long)size; // размер не указан — читаем до метки конца
        _winSize = (int)Math.Max(dict, 1u << 16);
        _win = new byte[_winSize];
        _lit = P(0x300 << (_lc + _lp));
        if (In() != 0) throw new InvalidDataException("архив повреждён");
        _range = 0xFFFFFFFF;
        for (int i = 0; i < 4; i++) _code = (_code << 8) | (uint)In();
    }

    int In()
    {
        if (_bufPos == _bufLen)
        {
            _bufLen = _in.Read(_buf, 0, _buf.Length);
            _bufPos = 0;
            if (_bufLen <= 0) throw new EndOfStreamException("архив оборван");
        }
        return _buf[_bufPos++];
    }

    int Bit(ushort[] p, int i)
    {
        uint v = p[i], bound = (_range >> 11) * v;
        int r;
        if (_code < bound) { p[i] = (ushort)(v + ((2048 - v) >> 5)); _range = bound; r = 0; }
        else { p[i] = (ushort)(v - (v >> 5)); _code -= bound; _range -= bound; r = 1; }
        if (_range < 1u << 24) { _range <<= 8; _code = (_code << 8) | (uint)In(); }
        return r;
    }

    uint Direct(int n)
    {
        uint res = 0;
        while (n-- > 0)
        {
            _range >>= 1;
            uint b = 0;
            if (_code >= _range) { _code -= _range; b = 1; }
            if (_range < 1u << 24) { _range <<= 8; _code = (_code << 8) | (uint)In(); }
            res = (res << 1) | b;
        }
        return res;
    }

    int Tree(ushort[] p, int bits)
    {
        int m = 1;
        for (int i = 0; i < bits; i++) m = (m << 1) + Bit(p, m);
        return m - (1 << bits);
    }

    uint Reverse(ushort[] p, int at, int bits)
    {
        int m = 1;
        uint s = 0;
        for (int i = 0; i < bits; i++) { int b = Bit(p, at + m); m = (m << 1) + b; s |= (uint)b << i; }
        return s;
    }

    int LenOf(LenDec l, int ps)
    {
        if (Bit(l.Choice, 0) == 0) return Tree(l.Low[ps], 3);
        if (Bit(l.Choice, 1) == 0) return 8 + Tree(l.Mid[ps], 3);
        return 16 + Tree(l.High, 8);
    }

    void Put(byte b)
    {
        _win[_pos] = b;
        if (++_pos == _winSize) { _pos = 0; _full = true; }
        _ready++; _total++; _left--;
    }

    byte Back(uint dist)
    {
        int i = _pos - (int)dist - 1;
        return _win[i < 0 ? i + _winSize : i];
    }

    /// <summary>Распаковать один байт или один повтор.</summary>
    void Step()
    {
        int ps = (int)(_total & ((1 << _pb) - 1));
        if (Bit(_isMatch, (_state << 4) + ps) == 0)
        {
            int prev = _total > 0 ? Back(0) : 0;
            int at = 0x300 * (((int)(_total & ((1 << _lp) - 1)) << _lc) + (prev >> (8 - _lc)));
            int sym = 1;
            if (_state >= 7)
            {
                int mb = Back(_rep0);
                do
                {
                    int k = (mb >> 7) & 1;
                    mb <<= 1;
                    int b = Bit(_lit, at + ((1 + k) << 8) + sym);
                    sym = (sym << 1) | b;
                    if (k != b) break;
                } while (sym < 0x100);
            }
            while (sym < 0x100) sym = (sym << 1) | Bit(_lit, at + sym);
            Put((byte)sym);
            _state = _state < 4 ? 0 : _state < 10 ? _state - 3 : _state - 6;
            return;
        }
        int len;
        if (Bit(_isRep, _state) != 0)
        {
            if (Bit(_repG0, _state) == 0)
            {
                if (Bit(_rep0Long, (_state << 4) + ps) == 0)
                {
                    _state = _state < 7 ? 9 : 11;
                    Put(Back(_rep0));
                    return;
                }
            }
            else
            {
                uint dist;
                if (Bit(_repG1, _state) == 0) dist = _rep1;
                else
                {
                    if (Bit(_repG2, _state) == 0) dist = _rep2;
                    else { dist = _rep3; _rep3 = _rep2; }
                    _rep2 = _rep1;
                }
                _rep1 = _rep0;
                _rep0 = dist;
            }
            len = LenOf(_repLen, ps);
            _state = _state < 7 ? 8 : 11;
        }
        else
        {
            _rep3 = _rep2; _rep2 = _rep1; _rep1 = _rep0;
            len = LenOf(_len, ps);
            _state = _state < 7 ? 7 : 10;
            int slot = Tree(_slot[Math.Min(len, 3)], 6);
            if (slot < 4) _rep0 = (uint)slot;
            else
            {
                int nb = (slot >> 1) - 1;
                _rep0 = (2u | ((uint)slot & 1)) << nb;
                if (slot < 14) _rep0 += Reverse(_posDec, (int)_rep0 - slot, nb);
                else { _rep0 += Direct(nb - 4) << 4; _rep0 += Reverse(_align, 0, 4); }
            }
            if (_rep0 == 0xFFFFFFFF) { _left = 0; return; } // метка конца
        }
        if (_rep0 >= (uint)(_full ? _winSize : _pos)) throw new InvalidDataException("архив повреждён");
        for (len += 2; len > 0 && _left > 0; len--) Put(Back(_rep0));
    }

    public override int Read(byte[] buf, int off, int count)
    {
        while (_ready < count && _left > 0 && _ready < _winSize / 2) Step();
        int n = Math.Min(count, _ready), done = 0;
        while (done < n)
        {
            int part = Math.Min(n - done, _winSize - _readPos);
            Buffer.BlockCopy(_win, _readPos, buf, off + done, part);
            _readPos = (_readPos + part) % _winSize;
            done += part;
        }
        _ready -= n;
        return n;
    }

    public override bool CanRead { get { return true; } }
    public override bool CanSeek { get { return false; } }
    public override bool CanWrite { get { return false; } }
    public override long Length { get { throw new NotSupportedException(); } }
    public override long Position { get { throw new NotSupportedException(); } set { throw new NotSupportedException(); } }
    public override void Flush() { }
    public override long Seek(long o, SeekOrigin r) { throw new NotSupportedException(); }
    public override void SetLength(long v) { throw new NotSupportedException(); }
    public override void Write(byte[] b, int o, int c) { throw new NotSupportedException(); }
}
