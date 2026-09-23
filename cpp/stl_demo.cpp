#include <iostream>
#include <vector>
#include <map>
#include <algorithm>
#include <numeric>
#include <string>
#include <iomanip>

struct WaferResult {
    std::string id;
    double bow_um;
};

int main() {
    std::vector<WaferResult> wafers = {
        {"W01", 25.3}, {"W02", -23.0}, {"W03", -11.3},
        {"W04", 0.4},  {"W05", 12.1},  {"W06", 31.8},
        {"W07", -5.2}, {"W08", 18.9}
    };

    std::cout << std::fixed << std::setprecision(1);

    // 1. Sort by bow, ascending -- like LINQ's OrderBy
    std::sort(wafers.begin(), wafers.end(),
              [](const WaferResult& a, const WaferResult& b) { return a.bow_um < b.bow_um; });

    std::cout << "Sorted by bow (ascending):\n";
    for (const auto& w : wafers)
        std::cout << "  " << w.id << ": " << w.bow_um << "\n";

    // 2. Filter: wafers out of spec (|bow| > 20) -- like LINQ's Where
    std::vector<WaferResult> out_of_spec;
    std::copy_if(wafers.begin(), wafers.end(), std::back_inserter(out_of_spec),
                 [](const WaferResult& w) { return std::abs(w.bow_um) > 20.0; });

    std::cout << "\nOut of spec (|bow| > 20 um):\n";
    for (const auto& w : out_of_spec)
        std::cout << "  " << w.id << ": " << w.bow_um << "\n";

    // 3. Find the worst wafer (max absolute bow) -- like LINQ's OrderByDescending().First()
    auto worst = std::max_element(wafers.begin(), wafers.end(),
                                   [](const WaferResult& a, const WaferResult& b) {
                                       return std::abs(a.bow_um) < std::abs(b.bow_um);
                                   });
    std::cout << "\nWorst wafer: " << worst->id << " (" << worst->bow_um << " um)\n";

    // 4. Any / All -- like LINQ's Any/All
    bool any_failed = std::any_of(wafers.begin(), wafers.end(),
                                   [](const WaferResult& w) { return std::abs(w.bow_um) > 30.0; });
    bool all_in_range = std::all_of(wafers.begin(), wafers.end(),
                                     [](const WaferResult& w) { return w.bow_um > -50.0 && w.bow_um < 50.0; });
    std::cout << "\nAny critically bad (>30 um)? " << std::boolalpha << any_failed << "\n";
    std::cout << "All within +-50 um? " << all_in_range << "\n";

    // 5. Sum and average -- like LINQ's Sum/Average
    double sum = std::accumulate(wafers.begin(), wafers.end(), 0.0,
                                  [](double acc, const WaferResult& w) { return acc + w.bow_um; });
    double average = sum / wafers.size();
    std::cout << std::fixed << std::setprecision(2);
    std::cout << "\nAverage bow: " << average << " um\n";

    // 6. Group by rough category, using std::map -- like LINQ's GroupBy
    std::map<std::string, int> category_counts;
    for (const auto& w : wafers) {
        std::string category = (w.bow_um > 20) ? "high" : (w.bow_um < -20) ? "low" : "normal";
        category_counts[category]++;   // map default-constructs to 0 on first access
    }

    std::cout << "\nCategory counts (map keeps keys sorted alphabetically):\n";
    for (const auto& [category, count] : category_counts)   // structured binding (C++17)
        std::cout << "  " << category << ": " << count << "\n";

    return 0;
}
