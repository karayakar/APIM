using StackExchange.Redis;

namespace Ayla.GatewayHost.Services;

public static class RedisScripts
{
    private const string Script = @"
local key         = KEYS[1]
local capacity    = tonumber(ARGV[1])
local tokens_per_s= tonumber(ARGV[2])
local now         = tonumber(ARGV[3])

local data = redis.call('HMGET', key, 'tokens', 'ts')
local tokens = tonumber(data[1])
local ts     = tonumber(data[2])

if tokens == nil then
  tokens = capacity
  ts = now
else
  local elapsed = math.max(0, now - ts)
  local refill = elapsed * tokens_per_s
  tokens = math.min(capacity, tokens + refill)
end

local allowed = 0
if tokens >= 1 then
  tokens = tokens - 1
  allowed = 1
end

redis.call('HMSET', key, 'tokens', tokens, 'ts', now)
redis.call('EXPIRE', key, 120)
return {allowed, tokens}
";

    public static async Task<(bool ok, double remaining)> TryConsumeAsync(
        IConnectionMultiplexer mux, string key, int capacity, int perMinute, CancellationToken ct)
    {
        var db = mux.GetDatabase();
        var perSecond = perMinute / 60.0;
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var res = (RedisResult[])await db.ScriptEvaluateAsync(Script,
            new RedisKey[] { key },
            new RedisValue[] { capacity, perSecond, now });

        var allowed = (int)res[0] == 1;
        var remaining = (double)(long)res[1];
        return (allowed, remaining);
    }
}