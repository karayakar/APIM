-- Seed minimal tenant/plan/consumer, upstream and http route to local httpbin (docker-compose 8081)
insert into "Tenants"("Id","Name","Enabled") values
 ('00000000-0000-0000-0000-000000000001','demo-tenant',true)
 on conflict do nothing;

insert into "Plans"("Id","Name","RequestsPerMinute","Burst") values
 ('00000000-0000-0000-0000-000000000001','basic',120,60)
 on conflict do nothing;

insert into "Consumers"("Id","TenantId","Name","ApiKeyHash","Enabled","PlanId") values
 ('00000000-0000-0000-0000-000000000001','00000000-0000-0000-0000-000000000001','demo-consumer',
 '00b89a6c9c0015eb235ab4efa92b93b9e7765d35e251094c292b8cb2434c344f', true,
 '00000000-0000-0000-0000-000000000001')
 on conflict do nothing;

insert into "Upstreams"("Id","Scheme","Host","Port","PathBase","ValidateServerCert") values
 ('00000000-0000-0000-0000-0000000000aa','http','localhost',8081,'',true)
 on conflict do nothing;

insert into "ApiRoutes"("Id","TenantId","Name","Protocol","MatchHost","MatchPathPrefix","ListenPort","RequireHttps","EnableWebSockets","EnableIdempotency","EnableRateLimit","EnableIpFilter","AllowedCidrsCsv","UpstreamId","RequestsPerMinute","Burst")
values
 ('00000000-0000-0000-0000-0000000000bb','00000000-0000-0000-0000-000000000001','echo-http',
  0,'localhost','/echo',8080,false,true,true,true,false,null,'00000000-0000-0000-0000-0000000000aa',120,60)
 on conflict do nothing;