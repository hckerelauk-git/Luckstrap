using Xunit;

// Locale 的测试会改线程/默认 UI 语言，和其它测试并行跑会互相干扰
[assembly: CollectionBehavior(DisableTestParallelization = true)]
