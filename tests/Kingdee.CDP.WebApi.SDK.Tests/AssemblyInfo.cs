using Xunit;

// KingdeeConfig 的配置文件路径是进程级静态状态，测试串行执行避免互相干扰。
[assembly: CollectionBehavior(DisableTestParallelization = true)]
