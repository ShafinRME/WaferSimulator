# C++ practice

Small, self-contained C++17 programs written and tested in Google Colab, covering
concurrency, OOP and STL — the C++ side of this project, alongside the C# tool
in `csharp/`.

Compiled with: `g++ -std=c++17 -Wall -Wextra -pthread <file>.cpp -o <name> && ./<name>`

| File                    | Demonstrates                                                                                                                                                                                                                         |
| ----------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ |
| `queue_demo.cpp`        | Hand-built thread-safe bounded queue (`std::mutex`, `std::condition_variable`) — the same producer-consumer pattern as `WaferScanner`/`WaferAnalyzer` in the C# project, built from first principles instead of `BlockingCollection` |
| `sensors.cpp`           | Abstract base class, pure virtual functions, `unique_ptr` ownership, RAII cleanup                                                                                                                                                    |
| `stl_demo.cpp`          | `<algorithm>` (`sort`, `copy_if`, `max_element`, `any_of`, `all_of`, `accumulate`), `std::map`, structured bindings — the C++ equivalents of the LINQ queries in the C# project                                                      |
| `p1_two_sum.cpp`        | Hash map lookup pattern                                                                                                                                                                                                              |
| `p2_bfs.cpp`            | Breadth-first search / shortest path on a graph                                                                                                                                                                                      |
| `p3_sliding_window.cpp` | Sliding window maximum with a deque, O(n)                                                                                                                                                                                            |
| `p4_binary_search.cpp`  | Binary search                                                                                                                                                                                                                        |
| `p5_top_k.cpp`          | Top-K via a bounded min-heap (`std::priority_queue`), O(n log k)                                                                                                                                                                     |
| `p6_state_machine.cpp`  | The same tool state machine as `WaferCore/ToolStateMachine.cs`, reimplemented in C++                                                                                                                                                 |
