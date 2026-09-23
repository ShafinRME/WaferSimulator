#include <iostream>
#include <vector>
#include <queue>
#include <string>
#include <cmath>
#include <algorithm>

struct Wafer {
    std::string id;
    double bow_um;
};

// Returns the k wafers with the largest |bow|, sorted worst-first.
std::vector<Wafer> topKWorst(const std::vector<Wafer>& wafers, int k) {
    // Min-heap ordered by |bow|: the SMALLEST of our "worst so far" sits on top,
    // so it's the first one we evict when something worse shows up.
    auto cmp = [](const Wafer& a, const Wafer& b) {
        return std::abs(a.bow_um) > std::abs(b.bow_um);   // reversed -> min-heap
    };
    std::priority_queue<Wafer, std::vector<Wafer>, decltype(cmp)> heap(cmp);

    for (const auto& w : wafers) {
        if ((int)heap.size() < k) {
            heap.push(w);
        } else if (std::abs(w.bow_um) > std::abs(heap.top().bow_um)) {
            heap.pop();
            heap.push(w);
        }
    }

    std::vector<Wafer> result;
    while (!heap.empty()) {
        result.push_back(heap.top());
        heap.pop();
    }
    // Heap pops smallest-|bow| first, so reverse to get worst-first order.
    std::reverse(result.begin(), result.end());
    return result;
}

int main() {
    std::vector<Wafer> wafers = {
        {"W01", 25.3}, {"W02", -23.0}, {"W03", -11.3}, {"W04", 0.4},
        {"W05", 12.1}, {"W06", 31.8},  {"W07", -5.2},  {"W08", 18.9}
    };

    auto worst3 = topKWorst(wafers, 3);

    std::cout << "Top 3 worst wafers (by |bow|):\n";
    for (const auto& w : worst3) {
        std::cout << "  " << w.id << ": " << w.bow_um << " um\n";
    }
    return 0;
}
