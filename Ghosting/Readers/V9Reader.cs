using System;
using Microsoft.Extensions.Logging;

namespace TNRD.Zeepkist.GTR.Ghosting.Readers;

public class V9Reader : V6Reader
{
    public V9Reader(IServiceProvider provider, ILogger<V9Reader> logger) : base(provider, logger) { }
    protected override int ExpectedVersion => 9;
}
