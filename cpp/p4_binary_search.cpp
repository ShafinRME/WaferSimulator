#include <iostream>
#include <vector>

int binarySearch(const std::vector<int>& nums, int target) {
    int lo = 0, hi = (int)nums.size() - 1;
    while (lo <= hi) {
        int mid = lo + (hi - lo) / 2;   // avoids overflow vs (lo+hi)/2
        if (nums[mid] == target) return mid;
        if (nums[mid] < target) lo = mid + 1;
        else hi = mid - 1;
    }
    return -1;   // not found
}

int main() {
    std::vector<int> sorted_bows = {-30, -23, -11, 0, 4, 12, 18, 25, 31};

    for (int target : {12, -30, 31, 99}) {
        int idx = binarySearch(sorted_bows, target);
        std::cout << "search " << target << " -> ";
        if (idx == -1) std::cout << "not found\n";
        else std::cout << "found at index " << idx << "\n";
    }
    return 0;
}
