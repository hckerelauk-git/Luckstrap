using System.Runtime.CompilerServices;
using System.Windows;

[assembly: ThemeInfo(
    ResourceDictionaryLocation.None, //where theme specific resource dictionaries are located
                                     //(if a resource is not found in the page,
                                     // or application resource dictionaries)
    ResourceDictionaryLocation.SourceAssembly //where the generic resource dictionary is located
                                              //(if a resource is not found in the page,
                                              // app, or any theme specific resource dictionaries)
)]

// 单元测试项目要能直接测 internal 的解析/比较逻辑
[assembly: InternalsVisibleTo("Bloxstrap.Tests")]
