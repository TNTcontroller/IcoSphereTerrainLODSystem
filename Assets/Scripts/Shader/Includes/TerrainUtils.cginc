uint Sum_Of_W_Row(uint w, uint n)
{
    uint temp=2*n+3;
    temp = temp-w;
    temp = temp * w;
    temp = temp>>1;
    return temp;
    // return (w * (2 * n - w + 3)) / 2;
}

uint IntCentroidCoordTo1DIdx(uint u, uint v, uint w, uint n)
{
    uint S_w = Sum_Of_W_Row(w, n);
    return S_w + u;
}